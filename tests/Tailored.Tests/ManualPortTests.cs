namespace Tailored.Tests;

/// <summary>
/// Hand ports of the upstream assertions that tools/port-tests/extract.mjs reports as non-literal
/// (test.each loops over interpolated strings) and of the test files that build their own
/// twMerge instance (prefixes, lazy-initialization, experimental-parse-class-name — the last two
/// live in ConfigTests). Keep in sync with the skipped list printed by extract.mjs.
/// </summary>
public class ManualPortTests
{
    private static readonly Tailor Tw = Tailor.Default;

    [Test]
    public async Task Arbitrary_variants_with_quoted_and_escaped_delimiters()
    {
        // Upstream arbitrary-variants.test.ts, the test.each over modifiers.
        string[] modifiers =
        [
            "data-[label='[']",
            "data-[label=']']",
            "data-[label='(']",
            "data-[label=')']",
            """data-[label="["]""",
            """data-[label=")"]""",
            "[&[data-label='[']]",
            "[&[data-label=']']]",
            "[&[data-label='(']]",
            "[&[data-label=')']]",
            """data-[label='it\'s[']""",
            """data-[label="say\"("]""",
            """data-[label='"[']""",
            """data-[label="'("]""",
            """data-[label='\\']""",
            "data-[label='open']",
            """data-[label=\']""",
        ];

        foreach (var modifier in modifiers)
        {
            await Assert
                .That(Tw.Merge($"{modifier}:p-2", $"{modifier}:p-4"))
                .IsEqualTo($"{modifier}:p-4");

            var expected = modifier.StartsWith('[')
                ? $"{modifier}:hover:p-2 hover:{modifier}:p-4"
                : $"hover:{modifier}:p-4";
            await Assert
                .That(Tw.Merge($"{modifier}:hover:p-2", $"hover:{modifier}:p-4"))
                .IsEqualTo(expected);

            await Assert
                .That(Tw.Merge($"{modifier}:leading-8!", $"{modifier}:text-lg/7!"))
                .IsEqualTo($"{modifier}:text-lg/7!");
        }
    }

    [Test]
    public async Task Quoted_delimiters_in_arbitrary_values()
    {
        // Upstream arbitrary-values.test.ts, the test.each over content- classes.
        string[] classNames =
        [
            "content-[']:_hello']",
            """content-["]:_hello"]""",
            """content-['it\'s]:_hello']""",
            """content-["say\"]:_hello"]""",
            """content-['\\']""",
        ];

        foreach (var className in classNames)
        {
            await Assert
                .That(Tw.Merge(className, "content-['world']"))
                .IsEqualTo("content-['world']");
            await Assert.That(Tw.Merge("content-['world']", className)).IsEqualTo(className);
        }
    }

    [Test]
    public async Task Color_functions_with_percentages_are_colors()
    {
        // Upstream colors.test.ts, the test.each over contrast-color / device-cmyk.
        foreach (
            var color in new[] { "contrast-color(hsl(0_0%_0%))", "device-cmyk(0%_0%_0%_100%)" }
        )
        {
            await Assert
                .That(Tw.Merge("text-[12px]", $"text-[{color}]"))
                .IsEqualTo($"text-[12px] text-[{color}]");
            await Assert
                .That(Tw.Merge($"text-[{color}]", "text-[12px]"))
                .IsEqualTo($"text-[{color}] text-[12px]");
            await Assert
                .That(Tw.Merge("text-red-500", $"text-[{color}]"))
                .IsEqualTo($"text-[{color}]");
            await Assert
                .That(Tw.Merge($"text-[{color}]", "text-red-500"))
                .IsEqualTo("text-red-500");

            // Border and stroke widths stay: the arbitrary value sets the color, not the width.
            await Assert
                .That(Tw.Merge("border-2", $"border-[{color}]"))
                .IsEqualTo($"border-2 border-[{color}]");
            await Assert
                .That(Tw.Merge($"border-[{color}]", "border-2"))
                .IsEqualTo($"border-[{color}] border-2");
            await Assert
                .That(Tw.Merge("stroke-2", $"stroke-[{color}]"))
                .IsEqualTo($"stroke-2 stroke-[{color}]");
            await Assert
                .That(Tw.Merge($"stroke-[{color}]", "stroke-2"))
                .IsEqualTo($"stroke-[{color}] stroke-2");
        }
    }

    [Test]
    public async Task Mask_arbitrary_positions_remain_independent_from_colors()
    {
        // Upstream mask-image.test.ts, the loop over position values.
        string[] positions =
        [
            "[20px]",
            "[20%]",
            "[length:20px]",
            "[number:20]",
            "[0]",
            "[.25turn]",
            "[angle:45deg]",
            "[var(--position)]",
            "[calc(100%-1rem)]",
            "(--position)",
            "(length:--position)",
            "(number:--position)",
            "(angle:--position)",
        ];

        foreach (var position in positions)
        {
            await Assert
                .That(Tw.Merge($"mask-r-from-red-500 mask-x-from-{position}"))
                .IsEqualTo($"mask-r-from-red-500 mask-x-from-{position}");
            await Assert
                .That(Tw.Merge($"mask-b-to-{position} mask-y-to-blue-500"))
                .IsEqualTo($"mask-b-to-{position} mask-y-to-blue-500");
            await Assert
                .That(Tw.Merge($"mask-l-from-10% mask-x-from-{position}"))
                .IsEqualTo($"mask-x-from-{position}");
            await Assert
                .That(Tw.Merge($"mask-t-to-{position} mask-y-to-80%"))
                .IsEqualTo("mask-y-to-80%");
            await Assert
                .That(Tw.Merge($"mask-x-from-10% mask-r-from-{position}"))
                .IsEqualTo($"mask-x-from-10% mask-r-from-{position}");
        }

        // The loop over gradient shapes.
        foreach (var shape in new[] { "linear", "radial", "conic" })
        {
            await Assert
                .That(Tw.Merge($"mask-{shape}-from-red-500 mask-{shape}-from-(--position)"))
                .IsEqualTo($"mask-{shape}-from-red-500 mask-{shape}-from-(--position)");
            await Assert
                .That(Tw.Merge($"mask-{shape}-to-50% mask-{shape}-to-[20%]"))
                .IsEqualTo($"mask-{shape}-to-[20%]");
        }
    }

    [Test]
    public async Task Config_factory_runs_once_on_first_real_merge()
    {
        // Port of upstream lazy-initialization.test.ts; ours is even lazier: a trivial call that
        // cannot use the config (empty join, overrides-less MergeOver) does not build it at all.
        var calls = 0;
        var merger = new Tailor(() =>
        {
            calls++;
            return TailoredConfig.GetDefault();
        });

        await Assert.That(calls).IsEqualTo(0);
        await Assert.That(merger.Merge("")).IsEqualTo("");
        await Assert.That(merger.MergeOver("p-1", "")).IsEqualTo("p-1");
        await Assert.That(calls).IsEqualTo(0);

        await Assert.That(merger.Merge("px-2 p-3 p-4")).IsEqualTo("p-4");
        await Assert.That(merger.MergeOver("p-1", "p-2")).IsEqualTo("p-2");
        await Assert.That(calls).IsEqualTo(1);
    }
}
