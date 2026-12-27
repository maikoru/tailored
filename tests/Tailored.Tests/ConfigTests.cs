using static Tailored.Validators;

namespace Tailored.Tests;

/// <summary>Hand ports of tailwind-merge's extend-tailwind-merge, theme, prefixes and experimental-parse-class-name tests.</summary>
public class ConfigTests
{
    private static ConfigExtension FooExtension()
    {
        var extension = new ConfigExtension { CacheSize = 20 };
        extension.Extend.ClassGroups["fooKey"] = [new ClassObject { ["fooKey"] = ["bar", "baz"] }];
        extension.Extend.ClassGroups["fooKey2"] =
        [
            new ClassObject { ["fooKey"] = ["qux", "quux"] },
            "other-2",
        ];
        extension.Extend.ClassGroups["otherKey"] = ["nother", "group"];
        extension.Extend.ConflictingClassGroups["fooKey"] = ["otherKey"];
        extension.Extend.ConflictingClassGroups["otherKey"] = ["fooKey", "fooKey2"];
        return extension;
    }

    private static async Task AssertFooBehavior(Tailor merge)
    {
        await Assert.That(merge.Merge("")).IsEqualTo("");
        await Assert
            .That(merge.Merge("my-modifier:fooKey-bar my-modifier:fooKey-baz"))
            .IsEqualTo("my-modifier:fooKey-baz");
        await Assert
            .That(merge.Merge("other-modifier:fooKey-bar other-modifier:fooKey-baz"))
            .IsEqualTo("other-modifier:fooKey-baz");
        await Assert.That(merge.Merge("group fooKey-bar")).IsEqualTo("fooKey-bar");
        await Assert.That(merge.Merge("fooKey-bar group")).IsEqualTo("group");
        await Assert.That(merge.Merge("group other-2")).IsEqualTo("group other-2");
        await Assert.That(merge.Merge("other-2 group")).IsEqualTo("group");
        await Assert.That(merge.Merge("p-10 p-20")).IsEqualTo("p-20");
        await Assert
            .That(merge.Merge("hover:focus:p-10 focus:hover:p-20"))
            .IsEqualTo("focus:hover:p-20");
    }

    [Test]
    public async Task Extend_with_single_config()
    {
        await AssertFooBehavior(Tailor.Extend(FooExtension()));
    }

    [Test]
    public async Task Extend_with_multiple_configs()
    {
        var merge = Tailor.Extend(FooExtension(), config =>
        {
            config.ClassGroups["secondConfigKey"] = ["hi-there", "hello"];
            return config;
        });

        await AssertFooBehavior(merge);
        await Assert
            .That(merge.Merge("other-modifier:hi-there other-modifier:hello"))
            .IsEqualTo("other-modifier:hello");
    }

    [Test]
    public async Task Extend_with_function_config()
    {
        var merge = Tailor.Extend(config =>
        {
            config.CacheSize = 20;
            config.ClassGroups["fooKey"] = [new ClassObject { ["fooKey"] = ["bar", "baz"] }];
            config.ClassGroups["fooKey2"] =
            [
                new ClassObject { ["fooKey"] = ["qux", "quux"] },
                "other-2",
            ];
            config.ClassGroups["otherKey"] = ["nother", "group"];
            config.ConflictingClassGroups["fooKey"] = ["otherKey"];
            config.ConflictingClassGroups["otherKey"] = ["fooKey", "fooKey2"];
            return config;
        });

        await AssertFooBehavior(merge);
    }

    [Test]
    public async Task Override_and_extend()
    {
        var merge = Tailor.Extend(e =>
        {
            e.CacheSize = 20;
            e.Override.ClassGroups["shadow"] = ["shadow-100", "shadow-200"];
            e.Override.ClassGroups["customKey"] = ["custom-100"];
            e.Override.ConflictingClassGroups["p"] = ["px"];
            e.Extend.ClassGroups["shadow"] = ["shadow-300"];
            e.Extend.ClassGroups["customKey"] = ["custom-200"];
            e.Extend.ClassGroups["font-size"] = ["text-foo"];
            e.Extend.ConflictingClassGroups["m"] = ["h"];
        });

        await Assert
            .That(merge.Merge("shadow-lg shadow-100 shadow-200"))
            .IsEqualTo("shadow-lg shadow-200");
        await Assert.That(merge.Merge("custom-100 custom-200")).IsEqualTo("custom-200");
        await Assert.That(merge.Merge("text-lg text-foo")).IsEqualTo("text-foo");
        await Assert.That(merge.Merge("px-3 py-3 p-3")).IsEqualTo("py-3 p-3");
        await Assert.That(merge.Merge("p-3 px-3 py-3")).IsEqualTo("p-3 px-3 py-3");
        await Assert.That(merge.Merge("mx-2 my-2 h-2 m-2")).IsEqualTo("m-2");
        await Assert.That(merge.Merge("m-2 mx-2 my-2 h-2")).IsEqualTo("m-2 mx-2 my-2 h-2");
    }

    [Test]
    public async Task Theme_scale_can_be_extended()
    {
        var merge = Tailor.Extend(e =>
        {
            e.Extend.Theme["spacing"] = ["my-space"];
            e.Extend.Theme["leading"] = ["my-leading"];
        });

        await Assert
            .That(merge.Merge("p-3 p-my-space p-my-margin"))
            .IsEqualTo("p-my-space p-my-margin");
        await Assert
            .That(merge.Merge("leading-3 leading-my-space leading-my-leading"))
            .IsEqualTo("leading-my-leading");
    }

    [Test]
    public async Task Theme_object_can_be_extended()
    {
        var merge = Tailor.Extend(e =>
        {
            e.Extend.Theme["my-theme"] = ["hallo", "hello"];
            e.Extend.ClassGroups["px"] =
            [
                new ClassObject { ["px"] = [ClassDefinition.FromTheme("my-theme")] },
            ];
        });

        await Assert.That(merge.Merge("p-3 p-hello p-hallo")).IsEqualTo("p-3 p-hello p-hallo");
        await Assert.That(merge.Merge("px-3 px-hello px-hallo")).IsEqualTo("px-hallo");
    }

    [Test]
    public async Task Leading_none_survives_leading_theme_override()
    {
        var merge = Tailor.Extend(e => e.Override.Theme["leading"] = ["tight"]);

        await Assert.That(merge.Merge("leading-tight leading-none")).IsEqualTo("leading-none");
        await Assert.That(merge.Merge("leading-none leading-tight")).IsEqualTo("leading-tight");
        await Assert.That(merge.Merge("leading-4 leading-none")).IsEqualTo("leading-none");
    }

    [Test]
    public async Task Prefix_works()
    {
        var merge = Tailor.Extend(e => e.Prefix = "tw");

        await Assert.That(merge.Merge("tw:block tw:hidden")).IsEqualTo("tw:hidden");
        await Assert.That(merge.Merge("block hidden")).IsEqualTo("block hidden");
        await Assert.That(merge.Merge("tw:p-3 tw:p-2")).IsEqualTo("tw:p-2");
        await Assert.That(merge.Merge("p-3 p-2")).IsEqualTo("p-3 p-2");
        await Assert.That(merge.Merge("tw:right-0! tw:inset-0!")).IsEqualTo("tw:inset-0!");
        await Assert
            .That(merge.Merge("tw:hover:focus:right-0! tw:focus:hover:inset-0!"))
            .IsEqualTo("tw:focus:hover:inset-0!");
    }

    [Test]
    public async Task Experimental_parse_default_case()
    {
        var merge = Tailor.Extend(e =>
            e.ExperimentalParseClassName = p => p.ParseClassName(p.ClassName)
        );
        await Assert.That(merge.Merge("px-2 py-1 p-3")).IsEqualTo("p-3");
    }

    [Test]
    public async Task Experimental_parse_strips_first_three_characters()
    {
        var merge = Tailor.Extend(e =>
            e.ExperimentalParseClassName = p => p.ParseClassName(p.ClassName[3..])
        );
        await Assert.That(merge.Merge("barpx-2 foopy-1 lolp-3")).IsEqualTo("lolp-3");
    }

    [Test]
    public async Task Experimental_parse_ignores_breakpoint_modifiers()
    {
        HashSet<string> breakpoints = new(StringComparer.Ordinal) { "sm", "md", "lg", "xl", "2xl" };
        var merge = Tailor.Extend(e =>
            e.ExperimentalParseClassName = p =>
            {
                var parsed = p.ParseClassName(p.ClassName);
                return parsed with
                {
                    Modifiers = [.. parsed.Modifiers.Where(m => !breakpoints.Contains(m))],
                };
            }
        );

        await Assert
            .That(merge.Merge("md:px-2 hover:py-4 py-1 lg:p-3"))
            .IsEqualTo("hover:py-4 lg:p-3");
    }

    [Test]
    public async Task Custom_validator_in_class_group()
    {
        var merge = Tailor.Extend(e =>
            e.Extend.ClassGroups["glow"] = [
                new ClassObject
                {
                    ["glow"] =
                    [
                        "none",
                        IsNumber,
                        (ClassValidator)(v => v.StartsWith("brand", StringComparison.Ordinal)),
                    ],
                },
            ]
        );

        await Assert.That(merge.Merge("glow-2 glow-brand-red")).IsEqualTo("glow-brand-red");
        await Assert.That(merge.Merge("glow-none glow-xyz")).IsEqualTo("glow-none glow-xyz");
    }

    [Test]
    public async Task Default_config_is_a_fresh_copy()
    {
        var first = TailoredConfig.GetDefault();
        first.ClassGroups.Clear();
        var second = TailoredConfig.GetDefault();

        await Assert.That(second.ClassGroups.Count).IsGreaterThan(100);
        await Assert.That(Tailor.Default.Merge("p-1 p-2")).IsEqualTo("p-2");
    }

    [Test]
    public async Task Extension_does_not_mutate_shared_lists()
    {
        var config = TailoredConfig.GetDefault();
        List<string> shared = ["a"];
        config.ConflictingClassGroups["x"] = shared;
        config.ConflictingClassGroups["y"] = shared;

        var extension = new ConfigExtension();
        extension.Extend.ConflictingClassGroups["x"] = ["b"];
        config.Merge(extension);

        await Assert.That(config.ConflictingClassGroups["y"]).IsEquivalentTo(new[] { "a" });
        await Assert.That(config.ConflictingClassGroups["x"]).IsEquivalentTo(new[] { "a", "b" });
    }
}
