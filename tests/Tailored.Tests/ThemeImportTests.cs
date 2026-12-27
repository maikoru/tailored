namespace Tailored.Tests;

/// <summary>
/// ThemeImport narrows permissive default scales to the keys a real @theme block defines, so
/// look-alike classes stop being recognized — without touching Merge's upstream semantics.
/// </summary>
public class ThemeImportTests
{
    private const string Css = """
        /* entry css */
        @layer base { body { font: 1rem/1.5 sans-serif; } }

        @theme {
          --color-brand: #7c3aed;
          --color-ink: #141414;
          --font-display: "Segoe UI", sans-serif;
          --text-hero: 3rem;
          --font-weight-black: 900;
          --radius-card: 0.5rem;
          --spacing: 0.25rem;
        }
        """;

    private static readonly Tailor Strict = Tailor.Extend(e => ThemeImport.ApplyTo(e, Css));
    private static readonly Tailor Default = Tailor.Default;

    [Test]
    public async Task Imported_namespaces_become_their_real_keys_only()
    {
        // color: default IsAny recognizes anything; imported only brand/ink are Tailwind classes.
        await Assert.That(Default.Merge("bg-brand bg-anything")).IsEqualTo("bg-anything");
        await Assert.That(Strict.Merge("bg-brand bg-anything")).IsEqualTo("bg-brand bg-anything");
        await Assert.That(Strict.Merge("bg-brand bg-ink")).IsEqualTo("bg-ink");
    }

    [Test]
    public async Task Tshirt_guessing_dies_where_the_theme_says_no()
    {
        // text: default scale is the T-shirt validator, so "xs" and "1000xl" are both font sizes;
        // the theme says only "hero" is, and the two become unrelated external classes.
        await Assert.That(Default.Merge("text-xs text-1000xl")).IsEqualTo("text-1000xl");
        await Assert.That(Strict.Merge("text-xs text-1000xl")).IsEqualTo("text-xs text-1000xl");
        await Assert.That(Strict.Merge("text-hero text-xs")).IsEqualTo("text-hero text-xs");
    }

    [Test]
    public async Task Longest_namespace_matches_first()
    {
        // --font-weight-black: font-weight "black", never font "weight-black".
        await Assert.That(Default.Merge("font-black font-bold")).IsEqualTo("font-bold");
        await Assert.That(Strict.Merge("font-black font-bold")).IsEqualTo("font-black font-bold");
    }

    [Test]
    public async Task Scalar_definitions_are_skipped_and_dynamic_scales_keep_working()
    {
        // --spacing has no key: spacing stays validator-driven, p-4 still merges in strict mode.
        await Assert.That(Strict.Merge("p-3 p-4")).IsEqualTo("p-4");
        await Assert
            .That(Strict.Merge("rounded-card rounded-lg"))
            .IsEqualTo("rounded-card rounded-lg");
    }

    [Test]
    public async Task Namespaces_without_theme_entries_stay_permissive()
    {
        // leading was not in @theme: default behavior survives untouched.
        await Assert.That(Strict.Merge("leading-6 leading-4")).IsEqualTo("leading-4");
        await Assert.That(Strict.Merge("m-1 m-2")).IsEqualTo("m-2");
    }

    [Test]
    public async Task Empty_css_changes_nothing()
    {
        var merger = Tailor.Extend(e => ThemeImport.ApplyTo(e, string.Empty));
        await Assert.That(merger.Merge("bg-brand bg-anything")).IsEqualTo("bg-anything");
    }
}
