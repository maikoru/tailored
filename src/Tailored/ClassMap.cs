// Ported from tailwind-merge class-group-utils.ts and sort-modifiers.ts (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

namespace Tailored;

/// <summary>
/// The trie built from <see cref="TailoredConfig.ClassGroups"/>: class parts split on <c>-</c>
/// lead to nodes that name a class group or hold validators for the rest of the class.
/// </summary>
internal sealed class ClassMap
{
    private const char ClassPartSeparator = '-';

    // Two dots, because one dot is used as prefix for class groups in plugins.
    private const string ArbitraryPropertyPrefix = "arbitrary..";

    private readonly ClassPartNode _root;
    private readonly Dictionary<string, List<string>> _conflictingClassGroups;
    private readonly Dictionary<string, List<string>> _postfixConflicts;

    internal ClassMap(TailoredConfig config)
    {
        _root = new ClassPartNode();
        foreach (var (classGroupId, group) in config.ClassGroups)
        {
            ProcessClassGroup(group, _root, classGroupId, config.Theme);
        }

        // Snapshot, so a later mutation of the config cannot change a built instance.
        _conflictingClassGroups = config.ConflictingClassGroups.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.ToList(),
            StringComparer.Ordinal
        );

        // With a postfix modifier, a group conflicts with its base conflicts plus its modifier conflicts.
        _postfixConflicts = config.ConflictingClassGroupModifiers.ToDictionary(
            kv => kv.Key,
            kv =>
                _conflictingClassGroups.TryGetValue(kv.Key, out var baseConflicts)
                    ? [.. baseConflicts, .. kv.Value]
                    : kv.Value.ToList(),
            StringComparer.Ordinal
        );
    }

    internal string? GetClassGroupId(string className)
    {
        if (className.StartsWith('[') && className.EndsWith(']'))
        {
            return GetGroupIdForArbitraryProperty(className);
        }

        var classParts = className.Split(ClassPartSeparator);

        // Negative values like `-inset-1` start with an empty part; assume they are used correctly and skip it.
        var startIndex = classParts[0].Length == 0 && classParts.Length > 1 ? 1 : 0;
        return GetGroupRecursive(classParts, startIndex, _root);
    }

    internal IReadOnlyList<string> GetConflictingClassGroupIds(
        string classGroupId,
        bool hasPostfixModifier
    )
    {
        if (
            hasPostfixModifier
            && _postfixConflicts.TryGetValue(classGroupId, out var postfixConflicts)
        )
        {
            return postfixConflicts;
        }

        return _conflictingClassGroups.TryGetValue(classGroupId, out var conflicts)
            ? conflicts
            : [];
    }

    private static string? GetGroupRecursive(
        string[] classParts,
        int startIndex,
        ClassPartNode node
    )
    {
        if (classParts.Length - startIndex == 0)
        {
            return node.ClassGroupId;
        }

        if (node.NextPart?.TryGetValue(classParts[startIndex], out var next) == true)
        {
            var result = GetGroupRecursive(classParts, startIndex + 1, next);
            if (result is not null)
            {
                return result;
            }
        }

        if (node.Validators is not { } validators)
        {
            return null;
        }

        var classRest = string.Join(
            ClassPartSeparator,
            classParts,
            startIndex,
            classParts.Length - startIndex
        );
        foreach (var (classGroupId, validator) in validators)
        {
            if (validator(classRest))
            {
                return classGroupId;
            }
        }

        return null;
    }

    private static string? GetGroupIdForArbitraryProperty(string className)
    {
        var content = className[1..^1];
        var colonIndex = content.IndexOf(':');
        return colonIndex > 0 ? ArbitraryPropertyPrefix + content[..colonIndex] : null;
    }

    private static void ProcessClassGroup(
        IReadOnlyList<ClassDefinition> classGroup,
        ClassPartNode node,
        string classGroupId,
        OrderedDictionary<string, List<ClassDefinition>> theme
    )
    {
        foreach (var definition in classGroup)
        {
            switch (definition)
            {
                case LiteralClassDefinition literal:
                    (literal.Value.Length == 0 ? node : GetPart(node, literal.Value)).ClassGroupId =
                        classGroupId;
                    break;

                case ThemeGetter themeGetter:
                    ProcessClassGroup(themeGetter.Resolve(theme), node, classGroupId, theme);
                    break;

                case ValidatorClassDefinition validator:
                    (node.Validators ??= []).Add((classGroupId, validator.Validator));
                    break;

                case ClassObject obj:
                    foreach (var (key, value) in obj)
                    {
                        ProcessClassGroup(value, GetPart(node, key), classGroupId, theme);
                    }

                    break;

                default:
                    throw new InvalidOperationException(
                        $"Unsupported class definition '{definition?.GetType().Name ?? "null"}' in class group '{classGroupId}'."
                    );
            }
        }
    }

    private static ClassPartNode GetPart(ClassPartNode node, string path)
    {
        var current = node;
        foreach (var part in path.Split(ClassPartSeparator))
        {
            current.NextPart ??= new Dictionary<string, ClassPartNode>(StringComparer.Ordinal);
            if (!current.NextPart.TryGetValue(part, out var next))
            {
                next = new ClassPartNode();
                current.NextPart[part] = next;
            }

            current = next;
        }

        return current;
    }

    private sealed class ClassPartNode
    {
        public Dictionary<string, ClassPartNode>? NextPart { get; set; }

        public List<(string ClassGroupId, ClassValidator Validator)>? Validators { get; set; }

        public string? ClassGroupId { get; set; }
    }
}

/// <summary>
/// Sorts modifiers so equivalent variant stacks compare equal: plain modifiers sort ordinally
/// within runs; arbitrary (<c>[...]</c>) and order-sensitive modifiers keep their position.
/// </summary>
internal sealed class ModifierSorter(IEnumerable<string> orderSensitiveModifiers)
{
    private readonly HashSet<string> _orderSensitive = new(
        orderSensitiveModifiers,
        StringComparer.Ordinal
    );

    internal string SortAndJoin(IReadOnlyList<string> modifiers)
    {
        var result = new List<string>(modifiers.Count);
        var segment = new List<string>();

        foreach (var modifier in modifiers)
        {
            if (modifier.StartsWith('[') || _orderSensitive.Contains(modifier))
            {
                segment.Sort(StringComparer.Ordinal);
                result.AddRange(segment);
                segment.Clear();
                result.Add(modifier);
            }
            else
            {
                segment.Add(modifier);
            }
        }

        segment.Sort(StringComparer.Ordinal);
        result.AddRange(segment);
        return string.Join(':', result);
    }
}
