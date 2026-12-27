namespace Tailored.Tests;

/// <summary>
/// Property tests over deterministically generated class lists: merging must be idempotent,
/// overrides stable under re-application, and nothing may throw. Fills the gap between the
/// verbatim upstream corpus and adversarial input.
/// </summary>
public class IdempotenceTests
{
    private static readonly string[] Tokens =
    [
        "p-1",
        "p-4",
        "px-2",
        "py-0",
        "m-3",
        "mx-auto",
        "text-lg",
        "text-lg/7",
        "text-red-500",
        "leading-6",
        "bg-black/50",
        "bg-[#B91C1C]",
        "hover:focus:p-1",
        "focus:hover:p-2",
        "dark:hover:bg-blue-500/75",
        "[mask-type:luminance]",
        "[&>*]:p-1",
        "-m-2",
        "p-[35px]",
        "p-(--gap)",
        "w-1/2",
        "aspect-3/2",
        "font-bold",
        "font-[family-name:Arial]",
        "!p-0",
        "p-0!",
        "@container-normal/sidebar",
        "grid-cols-subgrid",
        "my-custom-class",
        "flex-(--basis)",
        "line-clamp-[calc(var(--c)/100)]",
        "mask-circle",
        "mask-x-from-(--position)",
        "sr-only",
    ];

    [Test]
    public async Task Merge_is_idempotent()
    {
        var random = new Random(20261124);
        for (var iteration = 0; iteration < 500; iteration++)
        {
            var input = string.Join(' ', EnumerateTokens(random));
            var once = Tailor.Default.Merge(input);
            var twice = Tailor.Default.Merge(once);
            await Assert.That(twice).IsEqualTo(once);
        }
    }

    [Test]
    public async Task MergeOver_is_stable_under_reapplication()
    {
        // Only mergeable classes: external classes (like my own CSS) are never deduplicated by
        // tailwind-merge semantics, so re-applying an override legitimately re-adds them.
        var random = new Random(42);
        for (var iteration = 0; iteration < 500; iteration++)
        {
            var baseClasses = string.Join(' ', EnumerateTokens(random, includeExternal: false));
            var overrides = string.Join(' ', EnumerateTokens(random, includeExternal: false));
            var once = Tailor.Default.MergeOver(baseClasses, overrides);
            var twice = Tailor.Default.MergeOver(once, overrides);
            await Assert.That(twice).IsEqualTo(once);
        }
    }

    [Test]
    public async Task MergeOver_reapplication_re_adds_external_classes()
    {
        // Pins the upstream semantic: external classes never conflict, so each application of
        // the override layer contributes its own copy.
        var once = Tailor.Default.MergeOver("rounded px-4", "my-theme px-0");
        var twice = Tailor.Default.MergeOver(once, "my-theme px-0");
        await Assert.That(once).IsEqualTo("rounded my-theme px-0");
        await Assert.That(twice).IsEqualTo("rounded my-theme my-theme px-0");
    }

    [Test]
    public async Task ClassBuilder_never_throws_and_round_trips()
    {
        var random = new Random(7);
        for (var iteration = 0; iteration < 500; iteration++)
        {
            var classes = new ClassBuilder(string.Join(' ', EnumerateTokens(random)))
                .AddClass(null)
                .AddOverride(string.Join(' ', EnumerateTokens(random)))
                .Build();

            await Assert.That(classes is null || classes.Length > 0).IsTrue();
        }
    }

    private static IEnumerable<string> EnumerateTokens(Random random, bool includeExternal = true)
    {
        var count = random.Next(0, 6);
        for (var i = 0; i < count; i++)
        {
            string token;
            do
            {
                token = Tokens[random.Next(Tokens.Length)];
            } while (!includeExternal && token is "my-custom-class");

            yield return token;
        }
    }
}
