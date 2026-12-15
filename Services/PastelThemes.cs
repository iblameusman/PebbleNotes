using System.Windows.Media;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace PebbleNotes.Services;

public sealed record PastelTheme(
    string Key,
    string Name,
    string SurfaceHex,
    string HeaderHex,
    string BorderHex,
    string InkHex,
    string MutedInkHex,
    string AccentHex,
    string PillBgHex,
    string SwatchHex
)
{
    public SolidColorBrush SurfaceBrush => CreateBrush(SurfaceHex);
    public SolidColorBrush HeaderBrush => CreateBrush(HeaderHex);
    public SolidColorBrush BorderBrush => CreateBrush(BorderHex);
    public SolidColorBrush InkBrush => CreateBrush(InkHex);
    public SolidColorBrush MutedInkBrush => CreateBrush(MutedInkHex);
    public SolidColorBrush AccentBrush => CreateBrush(AccentHex);
    public SolidColorBrush PillBgBrush => CreateBrush(PillBgHex);
    public SolidColorBrush SwatchBrush => CreateBrush(SwatchHex);

    private static SolidColorBrush CreateBrush(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}

public static class PastelThemes
{
    public static readonly IReadOnlyList<PastelTheme> All = new List<PastelTheme>
    {
        new(
            Key: "lavender",
            Name: "Lavender Pop",
            SurfaceHex: "#F7F0FF",
            HeaderHex: "#E8D4FF",
            BorderHex: "#D8B9FF",
            InkHex: "#2C1E4A",
            MutedInkHex: "#765E9E",
            AccentHex: "#8B5CF6",
            PillBgHex: "#EDE0FF",
            SwatchHex: "#C49BFF"
        ),
        new(
            Key: "peach",
            Name: "Peach Sorbet",
            SurfaceHex: "#FFF3EB",
            HeaderHex: "#FFDCC6",
            BorderHex: "#FFC5A1",
            InkHex: "#452312",
            MutedInkHex: "#966146",
            AccentHex: "#F97316",
            PillBgHex: "#FFE6D4",
            SwatchHex: "#FFAB76"
        ),
        new(
            Key: "mint",
            Name: "Mint Matcha",
            SurfaceHex: "#EBFAF2",
            HeaderHex: "#C9F2DC",
            BorderHex: "#A6E8C5",
            InkHex: "#153827",
            MutedInkHex: "#4A7D63",
            AccentHex: "#10B981",
            PillBgHex: "#D5F5E3",
            SwatchHex: "#6EE7B7"
        ),
        new(
            Key: "lemon",
            Name: "Lemon Zest",
            SurfaceHex: "#FFFCE3",
            HeaderHex: "#FFF1A8",
            BorderHex: "#FBE274",
            InkHex: "#42340B",
            MutedInkHex: "#8C7530",
            AccentHex: "#EAB308",
            PillBgHex: "#FFF5BE",
            SwatchHex: "#FDE047"
        ),
        new(
            Key: "berry",
            Name: "Berry Blush",
            SurfaceHex: "#FFEDF4",
            HeaderHex: "#FFCCE0",
            BorderHex: "#FFAEC9",
            InkHex: "#4A182D",
            MutedInkHex: "#965370",
            AccentHex: "#EC4899",
            PillBgHex: "#FFD9E8",
            SwatchHex: "#F988C0"
        ),
        new(
            Key: "sky",
            Name: "Sky Soda",
            SurfaceHex: "#EBF6FF",
            HeaderHex: "#C9E6FF",
            BorderHex: "#A3D4FF",
            InkHex: "#16304A",
            MutedInkHex: "#4F7599",
            AccentHex: "#3B82F6",
            PillBgHex: "#D6ECFF",
            SwatchHex: "#7CC4FF"
        ),
        new(
            Key: "coral",
            Name: "Coral Fizz",
            SurfaceHex: "#FFEFEC",
            HeaderHex: "#FFD0C7",
            BorderHex: "#FFB4A6",
            InkHex: "#4A1D18",
            MutedInkHex: "#965952",
            AccentHex: "#EF4444",
            PillBgHex: "#FFDDD6",
            SwatchHex: "#FCA59B"
        ),
        new(
            Key: "periwinkle",
            Name: "Periwinkle",
            SurfaceHex: "#EFF1FF",
            HeaderHex: "#D6DCFF",
            BorderHex: "#B8C2FF",
            InkHex: "#1E2452",
            MutedInkHex: "#5C659E",
            AccentHex: "#6366F1",
            PillBgHex: "#E0E4FF",
            SwatchHex: "#9EA8FF"
        )
    };

    public static PastelTheme Get(string? key) =>
        All.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
