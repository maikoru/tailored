// Ported from tailwind-merge create-tailwind-merge.ts, extend-tailwind-merge.ts and merge-classlist.ts
// (MIT, Copyright (c) 2021 Dany Castillo); see THIRD-PARTY-NOTICES.md.

using System.Globalization;
using System.Text;

namespace Tailored;

/// <summary>
/// Merges Tailwind CSS classes without style conflicts: when two classes set the same
/// property under the same variants, the later one wins and the earlier one is removed.
/// Instances are thread-safe; build one per configuration and reuse it.
/// </summary>
/// <remarks>
/// Most code builds class strings with <see cref="ClassBuilder"/>, which uses a merger for its
/// override layer. Call <see cref="Merge"/> or <see cref="MergeOver"/> directly to merge whole class lists.
/// <para>
/// The type is named <c>Tailor</c>, not <c>Tailored</c>: a type matching its namespace would bind
/// to the namespace instead of the class in files without a namespace declaration (top-level
/// statements), a trap this name avoids while the package and namespace keep the brand.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// Tailor.Default.Merge("px-2 py-1 bg-red hover:bg-dark-red", "p-3 bg-[#B91C1C]");
/// // → "hover:bg-dark-red p-3 bg-[#B91C1C]"
/// </code>
/// </example>
public sealed class Tailor
{
    private readonly Lazy<Engine> _engine;

    /// <summary>Creates a merger from a config factory followed by transforms applied in order.</summary>
    /// <remarks>
    /// The config is built lazily on the first merge, as upstream's <c>createTailored</c>.
    /// </remarks>
    /// <param name="createConfig">Creates the initial config.</param>
    /// <param name="transforms">Functions that each receive the previous config and return the next one.</param>
    public Tailor(
        Func<TailoredConfig> createConfig,
        params Func<TailoredConfig, TailoredConfig>[] transforms
    )
    {
        ArgumentNullException.ThrowIfNull(createConfig);
        ArgumentNullException.ThrowIfNull(transforms);
        _engine = new Lazy<Engine>(() =>
            new Engine(
                transforms.Aggregate(createConfig(), (config, transform) => transform(config))
            )
        );
    }

    /// <summary>Creates a merger for an already-built config. The config is not copied; do not mutate it afterwards.</summary>
    /// <param name="config">The config.</param>
    public Tailor(TailoredConfig config)
        : this(() => config)
    {
        ArgumentNullException.ThrowIfNull(config);
    }

    /// <summary>The merger for the default config.</summary>
    public static Tailor Default { get; } = new(TailoredConfig.GetDefault);

    /// <summary>
    /// Creates a merger whose config is the default one with <paramref name="extension"/> merged in,
    /// then <paramref name="transforms"/> applied. Equivalent to upstream's <c>extendTailored</c>.
    /// </summary>
    /// <param name="extension">The extension merged into the default config.</param>
    /// <param name="transforms">Further config transforms, applied in order.</param>
    /// <returns>The merger.</returns>
    public static Tailor Extend(
        ConfigExtension extension,
        params Func<TailoredConfig, TailoredConfig>[] transforms
    )
    {
        ArgumentNullException.ThrowIfNull(extension);
        return new Tailor(() => TailoredConfig.GetDefault().Merge(extension), transforms);
    }

    /// <summary>
    /// Creates a merger whose config is the default one passed through <paramref name="transforms"/>.
    /// Equivalent to upstream's <c>extendTailored(config =&gt; ...)</c>.
    /// </summary>
    /// <param name="transforms">Config transforms, applied in order.</param>
    /// <returns>The merger.</returns>
    public static Tailor Extend(params Func<TailoredConfig, TailoredConfig>[] transforms) =>
        new(TailoredConfig.GetDefault, transforms);

    /// <summary>Creates a merger with an extension configured in place.</summary>
    /// <param name="configure">Fills in the extension.</param>
    /// <returns>The merger.</returns>
    public static Tailor Extend(Action<ConfigExtension> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var extension = new ConfigExtension();
        configure(extension);
        return Extend(extension);
    }

    internal int CachedEntryCount => _engine.Value.Cache.Count + _engine.Value.LayeredCache.Count;

    /// <summary>Joins the class lists and resolves conflicts; later classes win.</summary>
    /// <param name="classLists">Class lists; null and empty entries are skipped.</param>
    /// <returns>The merged class string.</returns>
    public string Merge(params ReadOnlySpan<string?> classLists) =>
        MergeJoined(TwJoin.Join(classLists));

    /// <summary>
    /// Applies <paramref name="overrides"/> over <paramref name="baseClasses"/>: an override removes the
    /// base classes it conflicts with, and a later override beats an earlier one. Unlike
    /// <see cref="Merge"/>, base classes are not merged against each other; they are kept as written.
    /// </summary>
    /// <param name="baseClasses">The classes being overridden, for example a component's own classes.</param>
    /// <param name="overrides">The overriding classes, for example a consumer's <c>Class</c> parameter.</param>
    /// <returns>The kept base classes followed by the merged overrides.</returns>
    public string MergeOver(string? baseClasses, string? overrides)
    {
        var baseList = baseClasses?.Trim() ?? string.Empty;
        var overrideList = overrides?.Trim() ?? string.Empty;
        if (overrideList.Length == 0)
        {
            return baseList;
        }

        if (baseList.Length == 0)
        {
            return MergeJoined(overrideList);
        }

        var engine = _engine.Value;

        // Both lists share one cache key; the base length prefix keeps it unambiguous.
        var key = string.Create(
            CultureInfo.InvariantCulture,
            $"{baseList.Length}:{baseList}{overrideList}"
        );
        if (engine.LayeredCache.TryGet(key, out var cached))
        {
            return cached;
        }

        var result = engine.MergeOver(baseList, overrideList);
        engine.LayeredCache.Set(key, result);
        return result;
    }

    /// <summary>
    /// Diagnostic merge: exactly what <see cref="Merge"/> returns, plus one decision per input
    /// class naming which later class evicted it and in which group. Deliberately never cached -
    /// the fast path throws away the owner information this walk keeps, and the answer is worth
    /// the rebuild only in tests and debugging.
    /// </summary>
    /// <param name="classList">The whole class list, as written.</param>
    /// <returns>The merge result and per-class decisions, in input order.</returns>
    public MergeOutcome Explain(string classList) => _engine.Value.Explain(classList);

    /// <summary>Diagnostic <see cref="MergeOver(string, string)"/>; base-class decisions come
    /// first, mirroring how the two layers are walked.</summary>
    /// <param name="baseList">The base class list.</param>
    /// <param name="overrideList">The override class list.</param>
    /// <returns>The layered merge result and decisions for both layers.</returns>
    public MergeOutcome ExplainOver(string baseList, string overrideList) =>
        _engine.Value.ExplainOver(baseList, overrideList);

    /// <summary>
    /// Registration sanity probe: samples class strings that are meant to merge under THIS
    /// config and reports the pass-through suspects - classes the default config resolves but
    /// this one no longer does (a group replaced instead of extended), and classes hitting a
    /// registered literal family prefix with an unregistered variant. Advisory by design: a
    /// finding names a probable mistake, but only the config's author knows whether wiping a
    /// group was the plan.
    /// </summary>
    /// <param name="samples">Class strings to probe.</param>
    /// <returns>Findings with reasons; an empty report means every sample behaved.</returns>
    public CheckReport Check(params string[] samples) => _engine.Value.Check(samples);

    private string MergeJoined(string classList)
    {
        // Upstream trims the joined lists before caching; without this " p-4" and "p-4" would
        // occupy separate cache entries. Trim does not allocate when there is nothing to remove.
        classList = classList.Trim();
        if (classList.Length == 0)
        {
            return classList;
        }

        var engine = _engine.Value;
        if (engine.Cache.TryGet(classList, out var cached))
        {
            return cached;
        }

        var result = engine.MergeClassList(classList);
        engine.Cache.Set(classList, result);
        return result;
    }

    private sealed class Engine(TailoredConfig config)
    {
        private readonly Func<string, ParsedClassName> _parseClassName = ClassNameParser.Create(
            config
        );
        private readonly ModifierSorter _sorter = new(config.OrderSensitiveModifiers);
        private readonly HashSet<string> _postfixLookupClassGroupIds = new(
            config.PostfixLookupClassGroups,
            StringComparer.Ordinal
        );
        private readonly ClassMap _classMap = new(config);

        internal LruCache Cache { get; } = new(config.CacheSize);

        internal LruCache LayeredCache { get; } = new(config.CacheSize);

        internal string MergeClassList(string classList)
        {
            // Set of `{variantModifiers}{important}{classGroupId}`, e.g. "float", "focus:hover:bg-color", "md!pr".
            var classGroupsInConflict = new HashSet<string>(StringComparer.Ordinal);
            var kept = MergeInto(Split(classList), classGroupsInConflict, record: true);
            return JoinReversed(kept, string.Empty, classList.Length);
        }

        internal string MergeOver(string baseList, string overrideList)
        {
            var classGroupsInConflict = new HashSet<string>(StringComparer.Ordinal);
            var keptOverrides = MergeInto(Split(overrideList), classGroupsInConflict, record: true);

            // Base classes are checked against the overrides' conflicts but add none of their own.
            var keptBase = MergeInto(Split(baseList), classGroupsInConflict, record: false);
            var prefix = JoinReversed(keptBase, string.Empty, baseList.Length);
            return JoinReversed(keptOverrides, prefix, baseList.Length + overrideList.Length + 1);
        }

        /// <summary>Diagnostic walk of MergeClassList: result plus decisions, input order.</summary>
        internal MergeOutcome Explain(string classList)
        {
            var classGroupsInConflict = new HashSet<string>(StringComparer.Ordinal);
            var owner = new Dictionary<string, string>(StringComparer.Ordinal);
            var decisions = new List<MergeDecision>();
            var kept = MergeInto(
                Split(classList),
                classGroupsInConflict,
                record: true,
                owner,
                decisions
            );
            decisions.Reverse();
            return new MergeOutcome(JoinReversed(kept, string.Empty, classList.Length), decisions);
        }

        /// <summary>Diagnostic walk of the layered merge; base decisions precede overrides.</summary>
        internal MergeOutcome ExplainOver(string baseList, string overrideList)
        {
            var classGroupsInConflict = new HashSet<string>(StringComparer.Ordinal);
            var owner = new Dictionary<string, string>(StringComparer.Ordinal);
            var overrideDecisions = new List<MergeDecision>();
            var keptOverrides = MergeInto(
                Split(overrideList),
                classGroupsInConflict,
                record: true,
                owner,
                overrideDecisions
            );

            var baseDecisions = new List<MergeDecision>();
            var keptBase = MergeInto(
                Split(baseList),
                classGroupsInConflict,
                record: false,
                owner,
                baseDecisions
            );

            var prefix = JoinReversed(keptBase, string.Empty, baseList.Length);
            var result = JoinReversed(
                keptOverrides,
                prefix,
                baseList.Length + overrideList.Length + 1
            );
            baseDecisions.Reverse();
            overrideDecisions.Reverse();
            baseDecisions.AddRange(overrideDecisions);
            return new MergeOutcome(result, baseDecisions);
        }

        /// <summary>Registration probe for the two silent failure modes (see the public Check docs).</summary>
        internal CheckReport Check(string[] samples)
        {
            var findings = new List<CheckFinding>();
            var defaultEngine = Tailor.Default._engine.Value;
            foreach (var sample in samples)
            {
                if (TryGetConflictKey(sample, out _, out _, out _))
                {
                    continue;
                }

                if (defaultEngine.TryGetConflictKey(sample, out _, out var defaultGroup, out _))
                {
                    findings.Add(
                        new CheckFinding(
                            sample,
                            $"the default config resolves this class (group \"{defaultGroup}\") but this one does not - a group replaced instead of extended?"
                        )
                    );
                    continue;
                }

                var baseName = _parseClassName(sample).BaseClassName;
                foreach (var definitions in config.ClassGroups.Values)
                {
                    var reason = FamilyMismatch(definitions, baseName);
                    if (reason is not null)
                    {
                        findings.Add(new CheckFinding(sample, reason));
                        break;
                    }
                }
            }

            return new CheckReport(findings);
        }

        /// <summary>A reason when the sample matches a literal family prefix whose variants lack
        /// its suffix; null when resolved, no family matches, or the family is not enumerable
        /// (validators and theme getters match values we cannot see - the check abstains).</summary>
        private static string? FamilyMismatch(List<ClassDefinition> definitions, string baseName)
        {
            foreach (var definition in definitions)
            {
                if (definition is not ClassObject entries)
                {
                    continue;
                }

                foreach (var family in entries)
                {
                    var prefix = family.Key + "-";
                    if (!baseName.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var suffix = baseName[prefix.Length..];
                    if (suffix.Length == 0)
                    {
                        continue;
                    }

                    if (family.Value.Any(v => v is not LiteralClassDefinition))
                    {
                        return null;
                    }

                    var literals = family
                        .Value.Cast<LiteralClassDefinition>()
                        .Select(v => v.Value)
                        .ToList();
                    return literals.Contains(suffix, StringComparer.Ordinal)
                        ? null
                        : $"family \"{family.Key}\" registers the literals [{string.Join(", ", literals)}]; the suffix \"{suffix}\" is not among them";
                }
            }

            return null;
        }

        private static string[] Split(string classList) =>
            classList.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        /// <summary>
        /// Walks <paramref name="classNames"/> right to left and returns the kept ones, last first.
        /// A class is dropped when its conflict key is already in <paramref name="classGroupsInConflict"/>;
        /// when <paramref name="record"/> is true, each kept class adds its own keys.
        /// </summary>
        private List<string> MergeInto(
            string[] classNames,
            HashSet<string> classGroupsInConflict,
            bool record,
            Dictionary<string, string>? owner = null,
            List<MergeDecision>? trace = null
        )
        {
            var kept = new List<string>(classNames.Length);

            for (var index = classNames.Length - 1; index >= 0; index--)
            {
                var originalClassName = classNames[index];
                if (
                    !TryGetConflictKey(
                        originalClassName,
                        out var modifierId,
                        out var classGroupId,
                        out var hasPostfixModifier
                    )
                )
                {
                    // External or not a Tailwind class: always kept.
                    trace?.Add(new MergeDecision(originalClassName, null, true, null));
                    kept.Add(originalClassName);
                    continue;
                }

                var key = modifierId + classGroupId;
                // Classes are processed right to left, so a key already present belongs to a LATER
                // class that owns this group. One set, two modes: record:true claims the key (!Add
                // is false exactly when a later class claimed it first), record:false only queries -
                // used for base classes, which may be evicted but never evict (see MergeOver).
                if (record ? !classGroupsInConflict.Add(key) : classGroupsInConflict.Contains(key))
                {
                    // Overridden by a later class. The owner map (diagnostic walks only) names it.
                    if (trace is not null)
                    {
                        trace.Add(
                            new MergeDecision(originalClassName, classGroupId, false, owner?[key])
                        );
                    }

                    continue;
                }

                if (record)
                {
                    foreach (
                        var group in _classMap.GetConflictingClassGroupIds(
                            classGroupId,
                            hasPostfixModifier
                        )
                    )
                    {
                        classGroupsInConflict.Add(modifierId + group);
                        if (owner is not null)
                        {
                            owner[modifierId + group] = originalClassName;
                        }
                    }
                }

                if (owner is not null)
                {
                    owner[key] = originalClassName;
                }

                trace?.Add(new MergeDecision(originalClassName, classGroupId, true, null));
                kept.Add(originalClassName);
            }

            return kept;
        }

        /// <summary>
        /// Finds the class's conflict key, <c>{variantModifiers}{important}</c> plus its class group id.
        /// Returns false for classes that never conflict: external (unprefixed) or not Tailwind.
        /// </summary>
        private bool TryGetConflictKey(
            string originalClassName,
            out string modifierId,
            out string classGroupId,
            out bool hasPostfixModifier
        )
        {
            modifierId = string.Empty;
            classGroupId = string.Empty;

            var parsed = _parseClassName(originalClassName);
            hasPostfixModifier = parsed.MaybePostfixModifierPosition is > 0;
            if (parsed.IsExternal)
            {
                return false;
            }

            var baseClassName = parsed.BaseClassName;
            string? groupId;

            if (hasPostfixModifier)
            {
                groupId = _classMap.GetClassGroupId(
                    baseClassName[..parsed.MaybePostfixModifierPosition!.Value]
                );

                var classGroupIdWithPostfix =
                    groupId is not null && _postfixLookupClassGroupIds.Contains(groupId)
                        ? _classMap.GetClassGroupId(baseClassName)
                        : null;
                if (
                    classGroupIdWithPostfix is not null
                    && !string.Equals(classGroupIdWithPostfix, groupId, StringComparison.Ordinal)
                )
                {
                    groupId = classGroupIdWithPostfix;
                    hasPostfixModifier = false;
                }
            }
            else
            {
                groupId = _classMap.GetClassGroupId(baseClassName);
            }

            if (groupId is null)
            {
                if (!hasPostfixModifier)
                {
                    return false;
                }

                // The '/' may belong to the value (aspect-3/2): try the whole class.
                groupId = _classMap.GetClassGroupId(baseClassName);
                if (groupId is null)
                {
                    return false;
                }

                hasPostfixModifier = false;
            }

            var modifiers = parsed.Modifiers;
            var variantModifier = modifiers.Count switch
            {
                0 => string.Empty,
                1 => modifiers[0],
                _ => _sorter.SortAndJoin(modifiers),
            };

            modifierId = parsed.HasImportantModifier
                ? variantModifier + ClassNameParser.ImportantModifier
                : variantModifier;
            classGroupId = groupId;
            return true;
        }

        private static string JoinReversed(List<string> kept, string prefix, int capacity)
        {
            var builder = new StringBuilder(prefix, Math.Max(capacity, prefix.Length));
            for (var i = kept.Count - 1; i >= 0; i--)
            {
                if (builder.Length > 0)
                {
                    builder.Append(' ');
                }

                builder.Append(kept[i]);
            }

            return builder.ToString();
        }
    }
}
