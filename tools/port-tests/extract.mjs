// Extracts `expect(twMerge(...)).toBe(...)` assertions from tailwind-merge's test files into JSON.
//
// Reads the test files as text and never executes them. Only files that use the default
// `twMerge` export are taken; files that build their own instance (extendTailored,
// createTailored) are ported by hand. Arguments must be literals: strings, arrays,
// null, undefined, false, 0. An assertion with anything else is listed as skipped.
//
// Usage: node tools/port-tests/extract.mjs <tailwind-merge/tests dir> <out.json>

import { readdirSync, readFileSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'

const [, , testsDir, outputPath] = process.argv
if (!testsDir || !outputPath) {
    console.error('usage: node extract.mjs <tests dir> <out.json>')
    process.exit(2)
}

const cases = []
const skippedFiles = []
const skippedCases = []
const NOT_LITERAL = Symbol('not a literal')

for (const file of readdirSync(testsDir).filter((f) => f.endsWith('.test.ts')).sort()) {
    const text = readFileSync(join(testsDir, file), 'utf8').replace(/\r\n/g, '\n')
    const usesDefault = /import\s*\{[^}]*\btwMerge\b[^}]*\}\s*from\s*'\.\.\/src'/.test(text)
    const redefines = /\b(const|let)\s+twMerge\s*=/.test(text)
    if (!usesDefault || redefines) {
        if (text.includes('twMerge(')) skippedFiles.push(file)
        continue
    }

    const marker = 'expect(twMerge('
    let from = 0
    while ((from = text.indexOf(marker, from)) >= 0) {
        const line = text.slice(0, from).split('\n').length
        const argsStart = from + marker.length
        const argsEnd = matchClose(text, argsStart - 1)
        const args = parseLiteral('[' + text.slice(argsStart, argsEnd) + ']', file, line)
        const rest = text.slice(argsEnd + 1)
        const toBe = /^\)\s*\.toBe\(/.exec(rest)
        if (!toBe) {
            skippedCases.push(`${file}:${line}`)
            from = argsEnd
            continue
        }
        const expectedStart = argsEnd + 1 + toBe[0].length
        const expectedEnd = matchClose(text, expectedStart - 1)
        const expected = parseLiteral(text.slice(expectedStart, expectedEnd), file, line)
        from = expectedEnd
        if (args === NOT_LITERAL || typeof expected !== 'string') {
            skippedCases.push(`${file}:${line}`)
            continue
        }
        cases.push({ name: `${file.replace('.test.ts', '')}:${line}`, args, expected })
    }
}

writeFileSync(outputPath, JSON.stringify(cases, null, 2) + '\n')
console.log(`wrote ${cases.length} cases to ${outputPath}`)
console.log(`non-literal assertions (port by hand): ${skippedCases.join(', ') || 'none'}`)
console.log(`files with custom instances (port by hand): ${skippedFiles.join(', ')}`)

// Index of the parenthesis/bracket that closes the one at `open`, skipping strings.
function matchClose(text, open) {
    let depth = 0
    for (let i = open; i < text.length; i++) {
        const c = text[i]
        if (c === "'" || c === '"' || c === '`') {
            i = skipString(text, i)
        } else if (c === '(' || c === '[' || c === '{') {
            depth++
        } else if (c === ')' || c === ']' || c === '}') {
            depth--
            if (depth === 0) return i
        }
    }
    fail(`unbalanced parentheses at offset ${open}`)
}

function skipString(text, start) {
    const quote = text[start]
    for (let i = start + 1; i < text.length; i++) {
        if (text[i] === '\\') i++
        else if (text[i] === quote) return i
    }
    fail('unterminated string')
}

// Converts a JS literal (strings in any quote style, arrays, null/undefined/false/0) to a value.
function parseLiteral(source, file, line) {
    let json = ''
    for (let i = 0; i < source.length; i++) {
        const c = source[i]
        if (c === "'" || c === '"' || c === '`') {
            const end = skipString(source, i)
            const raw = source.slice(i + 1, end)
            if (c === '`' && raw.includes('${')) return NOT_LITERAL // interpolated, port by hand
            json += JSON.stringify(unescapeJs(raw))
            i = end
        } else if (source.startsWith('//', i)) {
            i = source.indexOf('\n', i)
            if (i < 0) break
        } else {
            json += c
        }
    }
    json = json
        .replace(/\bundefined\b/g, 'null')
        .replace(/,(\s*[\]}])/g, '$1') // trailing commas
        .replace(/\s+/g, ' ')
        .trim()
        .replace(/,$/, '') // trailing comma after a single wrapped argument
    try {
        return JSON.parse(json)
    } catch {
        return NOT_LITERAL
    }
}

function unescapeJs(raw) {
    return raw.replace(/\\(.)/g, (_, c) => ({ n: '\n', t: '\t', r: '\r' })[c] ?? c)
}

function fail(message) {
    console.error(`extract.mjs: ${message}`)
    process.exit(1)
}
