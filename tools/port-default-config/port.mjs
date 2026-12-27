// Translates tailwind-merge's src/lib/default-config.ts into C# (DefaultConfig.cs).
//
// It reads the TypeScript as text and never executes it. The translation is purely
// syntactic and relies on the file's shape: theme getters (`const x = fromTheme('k')`),
// scale helpers (`const scaleX = () => [...] as const`) and one returned config object.
// When upstream changes that shape, this script fails loudly instead of guessing.
//
// Usage: node tools/port-default-config/port.mjs <path/to/default-config.ts> <out/DefaultConfig.cs> [version]

import { readFileSync, writeFileSync } from 'node:fs'

const [, , inputPath, outputPath, version = 'unknown'] = process.argv
if (!inputPath || !outputPath) {
    console.error('usage: node port.mjs <default-config.ts> <DefaultConfig.cs> [version]')
    process.exit(2)
}

const source = readFileSync(inputPath, 'utf8').replace(/\r\n/g, '\n')

// --- 1. Cut out the function body -------------------------------------------------------

const header = 'export const getDefaultConfig = () => {'
const start = source.indexOf(header)
if (start < 0) fail(`'${header}' not found`)
let body = source.slice(start + header.length)
body = body.slice(0, body.lastIndexOf('}')) // the function's closing brace

// --- 2. Line-level statement rewrites -----------------------------------------------------

let themeGetters = 0
body = body.replace(/const (\w+) = fromTheme\('([^']+)'\)/g, (_, name, key) => {
    themeGetters++
    return `var ${name} = FromTheme("${key}");`
})

let scales = 0
body = body.replace(/const (\w+) = \(\) =>/g, (_, name) => {
    scales++
    return `List<ClassDefinition> ${name}() =>`
})

const satisfies = /\}\s*as const satisfies Config<[^>]*>\s*$/
if (!satisfies.test(body)) fail('returned config does not end with `} as const satisfies Config<...>`')
body = body.replace(satisfies, '};\n')

const asConstCount = (body.match(/\]\s*as const/g) ?? []).length
if (asConstCount !== scales) fail(`expected ${scales} '] as const' scale endings, found ${asConstCount}`)
body = body.replace(/\]\s*as const/g, '];')

// --- 3. Tokenize and translate expressions --------------------------------------------------

const tokens = tokenize(body)
const out = []
const stack = [{ kind: 'block' }]
const top = () => stack[stack.length - 1]

const configKeys = new Map([
    ['cacheSize', 'CacheSize'],
    ['theme', 'Theme'],
    ['classGroups', 'ClassGroups'],
    ['conflictingClassGroups', 'ConflictingClassGroups'],
    ['conflictingClassGroupModifiers', 'ConflictingClassGroupModifiers'],
    ['postfixLookupClassGroups', 'PostfixLookupClassGroups'],
    ['orderSensitiveModifiers', 'OrderSensitiveModifiers'],
])

const validatorNames = new Set()

for (let i = 0; i < tokens.length; i++) {
    const token = tokens[i]
    const ctx = top()

    if (token.type === 'ws') {
        out.push(token.text)
        continue
    }

    if (token.type === 'comment') {
        // `/**` would be an XML doc comment in C#, misplaced inside a method body.
        out.push(token.text.startsWith('/**') ? '/*' + token.text.slice(3) : token.text)
        continue
    }

    // Object keys: `key:` or `'key':` right after `{` or `,`.
    if ((ctx.kind === 'object' || ctx.kind === 'config') && ctx.expectKey) {
        if (token.type !== 'ident' && token.type !== 'string') {
            if (token.text === '}') {
                // Trailing comma before the closing brace: fall through to the generic handler.
            } else {
                fail(`expected an object key, got '${token.text}' near: ${context(i)}`)
            }
        } else {
            const colon = nextSignificant(i)
            if (tokens[colon]?.text !== ':') fail(`expected ':' after key '${token.text}' near: ${context(i)}`)
            const key = token.type === 'string' ? token.value : token.text
            if (ctx.kind === 'config') {
                const property = configKeys.get(key)
                if (!property) fail(`unknown config key '${key}'`)
                out.push(`${property} =`)
            } else {
                out.push(`[${csString(key)}] =`)
            }
            // Skip whitespace/comments up to and including the colon.
            for (let j = i + 1; j < colon; j++) out.push(tokens[j].text)
            i = colon
            ctx.expectKey = false
            continue
        }
    }

    switch (token.text) {
        case '{': {
            const previous = tokens[previousSignificant(i)]
            if (previous?.text === 'return') {
                out.push('new TailoredConfig {')
                stack.push({ kind: 'config', expectKey: true })
            } else if (ctx.kind === 'array') {
                out.push('new ClassObject {')
                stack.push({ kind: 'object', expectKey: true })
            } else if (ctx.kind === 'config') {
                // Nested object initializer on a get-only dictionary property.
                out.push('{')
                stack.push({ kind: 'object', expectKey: true })
            } else {
                fail(`unexpected '{' in ${ctx.kind} near: ${context(i)}`)
            }
            continue
        }
        case '}':
        case ']':
        case ')': {
            const expected = { '}': ['object', 'config'], ']': ['array'], ')': ['paren'] }[token.text]
            if (!expected.includes(ctx.kind)) fail(`unbalanced '${token.text}' near: ${context(i)}`)
            stack.pop()
            out.push(token.text)
            continue
        }
        case '[':
            stack.push({ kind: 'array' })
            out.push('[')
            continue
        case '(':
            stack.push({ kind: 'paren' })
            out.push('(')
            continue
        case ',':
            if (ctx.kind === 'object' || ctx.kind === 'config') ctx.expectKey = true
            out.push(',')
            continue
        case '...':
            out.push('..')
            continue
    }

    if (token.type === 'string') {
        out.push(csString(token.value))
        continue
    }

    if (token.type === 'ident' && /^is[A-Z]\w*$/.test(token.text)) {
        validatorNames.add(token.text)
        out.push(token.text[0].toUpperCase() + token.text.slice(1))
        continue
    }

    out.push(token.text)
}

if (stack.length !== 1) fail(`unbalanced brackets at end of input (stack: ${stack.map((s) => s.kind).join(' > ')})`)

const translated = out
    .join('')
    .split('\n')
    .map((line) => (line.trim().length === 0 ? '' : '    ' + line.replace(/\s+$/, '')))
    .join('\n')
    .replace(/^\n+/, '')
    .replace(/\n+$/, '')

const csharp = `// <auto-generated>
// Translated from tailwind-merge ${version} src/lib/default-config.ts by tools/port-default-config/port.mjs.
// Do not edit by hand: change the translator or re-run it against a newer upstream version.
// tailwind-merge is MIT licensed, Copyright (c) 2021 Dany Castillo; see THIRD-PARTY-NOTICES.md.
// </auto-generated>

#pragma warning disable IDE0055, IDE0300, IDE0301

using static Tailored.ClassDefinition;
using static Tailored.Validators;

namespace Tailored;

internal static class DefaultConfig
{
    /// <summary>The tailwind-merge version the default config was translated from.</summary>
    internal const string UpstreamVersion = ${csString(version)};

    internal static TailoredConfig Create()
    {
${translated}
    }
}
`

writeFileSync(outputPath, csharp.replace(/\n/g, '\r\n'))
console.log(
    `wrote ${outputPath}: ${themeGetters} theme getters, ${scales} scales, ${validatorNames.size} validators referenced`,
)

// --- helpers ---------------------------------------------------------------------------------

function tokenize(text) {
    const result = []
    let i = 0
    while (i < text.length) {
        const c = text[i]
        const rest = text.slice(i)
        let m
        if ((m = /^\s+/.exec(rest))) {
            result.push({ type: 'ws', text: m[0] })
        } else if (rest.startsWith('//')) {
            const end = rest.indexOf('\n')
            result.push({ type: 'comment', text: end < 0 ? rest : rest.slice(0, end) })
        } else if (rest.startsWith('/*')) {
            const end = rest.indexOf('*/')
            if (end < 0) fail('unterminated block comment')
            result.push({ type: 'comment', text: rest.slice(0, end + 2) })
        } else if (c === "'" || c === '"') {
            let j = 1
            let value = ''
            while (j < rest.length && rest[j] !== c) {
                if (rest[j] === '\\') {
                    j++
                    value += rest[j]
                } else if (rest[j] === '\n') {
                    fail('unterminated string literal')
                } else {
                    value += rest[j]
                }
                j++
            }
            result.push({ type: 'string', text: rest.slice(0, j + 1), value })
        } else if (c === '`') {
            fail('template literals are not supported')
        } else if ((m = /^[A-Za-z_$][\w$]*/.exec(rest))) {
            result.push({ type: 'ident', text: m[0] })
        } else if ((m = /^[0-9]+/.exec(rest))) {
            result.push({ type: 'number', text: m[0] })
        } else if (rest.startsWith('...')) {
            result.push({ type: 'punct', text: '...' })
        } else if (rest.startsWith('=>')) {
            result.push({ type: 'punct', text: '=>' })
        } else {
            result.push({ type: 'punct', text: c })
        }
        i += result[result.length - 1].text.length
    }
    return result
}

function nextSignificant(i) {
    let j = i + 1
    while (j < tokens.length && (tokens[j].type === 'ws' || tokens[j].type === 'comment')) j++
    return j
}

function previousSignificant(i) {
    let j = i - 1
    while (j >= 0 && (tokens[j].type === 'ws' || tokens[j].type === 'comment')) j--
    return j
}

function csString(value) {
    return '"' + value.replace(/\\/g, '\\\\').replace(/"/g, '\\"') + '"'
}

function context(i) {
    return tokens
        .slice(Math.max(0, i - 8), i + 8)
        .map((t) => t.text)
        .join('')
        .replace(/\s+/g, ' ')
}

function fail(message) {
    console.error(`port.mjs: ${message}`)
    process.exit(1)
}
