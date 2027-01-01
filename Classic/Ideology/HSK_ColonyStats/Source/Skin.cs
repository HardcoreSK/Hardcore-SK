using UnityEngine;
using Verse;
using static HSK.ColonyStats.Readout;

namespace HSK.ColonyStats;

[StaticConstructorOnStartup]
internal static class Skin
{
    internal const float Header = 34f;
    private const float Inset = 12f;
    private static readonly Color Back = new Color32(20, 27, 33, 241);
    private static readonly Color Border = new Color32(83, 96, 104, 255);
    private static readonly Color Divider = new Color32(69, 82, 91, 220);
    private static readonly Color Tint = new Color32(144, 173, 195, 21);
    private static readonly string WealthTitle = "HSKCS_Wealth".Translate();
    private static readonly string Yesterday = "HSKCS_Yesterday".Translate();
    private static readonly string FoodTitle = "HSKCS_Food".Translate();
    private static readonly string MealTitle = "HSKCS_Meals".Translate();
    private static readonly string RawTitle = "HSKCS_Raw".Translate();
    private static readonly string SoonTitle = "HSKCS_Soon".Translate();
    private static readonly string LaterTitle = "HSKCS_Later".Translate();
    private static readonly string FeedTitle = "HSKCS_Feed".Translate();
    private static readonly string Days = "FT_Days".Translate();

    // Two small HUD glyphs with crisp one-pixel details at the native scale.
    private static readonly Texture2D Coins = Glyph(Gold,
        "..................",
        ".........++++++...",
        ".......+*******+..",
        "......+*********+.",
        "......-++*****++-.",
        "......-*--+++--*-.",
        ".......---------..",
        "......+*********+.",
        "...+++++++****++-.",
        "..+*******+----*-.",
        ".+*********+----..",
        ".-++*****++-****+.",
        ".-*--+++--*-**++-.",
        "..---------***-*-.",
        ".+*********+----..",
        ".-++*****++-......",
        ".-*--+++--*-......",
        "..---------.......");
    private static readonly Texture2D Grain = Glyph(Sage,
        "........+.........",
        ".......+**........",
        ".......+**-.......",
        "..+....***-...+...",
        "..+**...*-..**+...",
        "..+***..-..***+...",
        "...+***...***+....",
        "....--**.**--.....",
        "..+....-*-....+...",
        "..+**...*...**+...",
        "...+**..*..**+....",
        "....+**.*.**+.....",
        ".....--***--......",
        "........*-........",
        "........*-........",
        "........*-........",
        "........*-........",
        "..................");

    private static Texture2D Glyph(Color ink, params string[] pixels)
    {
        int n = pixels.Length;
        var texture = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                texture.SetPixel(x, n - 1 - y, pixels[y][x] switch
                {
                    '+' => Color.Lerp(ink, Color.white, .5f),
                    '*' => ink,
                    '-' => Color.Lerp(ink, Color.black, .36f),
                    _ => Color.clear
                });
        texture.Apply();
        return texture;
    }

    private static void Label(Rect box, string text, Color color, bool right = false, bool large = false)
    {
        Text.Anchor = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        Text.Font = large ? GameFont.Medium : GameFont.Small;
        if (large && Text.CalcSize(text).x > box.width) Text.Font = GameFont.Small;
        GUI.color = color;
        Widgets.Label(box, text.Truncate(box.width));
    }

    private static void Pair(Rect row, string label, string value, Color color)
    {
        Text.Font = GameFont.Small;
        float valueWidth = Mathf.Min(row.width, Mathf.Ceil(Text.CalcSize(value).x) + 2f);
        Label(new Rect(row.x, row.y, row.width - valueWidth - 4f, row.height), label, Muted);
        Label(new Rect(row.xMax - valueWidth, row.y, valueWidth, row.height), value, color, true);
    }

    internal static void Draw(Rect box, bool food, bool hover, bool overSpoilage)
    {
        var oldFont = Text.Font;
        var oldAnchor = Text.Anchor;
        var oldWrap = Text.WordWrap;
        var oldColor = GUI.color;
        try
        {
            Text.WordWrap = false;
            GUI.color = Color.white;
            Color accent = food ? Sage : Gold;
            Widgets.DrawBoxSolidWithOutline(box, Back, hover ? accent : Border);
            if (hover) Widgets.DrawBoxSolid(box.ContractedBy(1f), Tint);
            float left = box.x + Inset, right = box.xMax - Inset, top = box.y;
            GUI.DrawTexture(new Rect(left, top + 8f, 18f, 18f), food ? Grain : Coins);
            string title = food ? FoodTitle : WealthTitle, unit = food ? Days : "$";
            Text.Font = GameFont.Small;
            float titleWidth = Mathf.Min(94, Mathf.Ceil(Text.CalcSize(title).x) + 2);
            float unitWidth = Mathf.Min(42, Mathf.Ceil(Text.CalcSize(unit).x) + 2);
            Label(new Rect(left + 25f, top, titleWidth, Header), title, accent);
            float start = left + 25f + titleWidth + 4f;
            Color valueColor = food ? SupplyColor : Ink;
            Label(new Rect(start, top, right - start - unitWidth - 4f, Header),
                food ? Total : Wealth, valueColor, true, true);
            Label(new Rect(right - unitWidth, top + 2f, unitWidth, Header), unit, food ? valueColor : Gold, true);
            Widgets.DrawLineHorizontal(left, top + Header - 1f, right - left, Divider);
            var row = new Rect(left, top + Header, right - left, Layout.Row);
            if (!food)
            {
                Pair(row, Yesterday, Delta, ChangeColor);
                return;
            }
            float half = row.width / 2f;
            Pair(new Rect(left, row.y, half - 10f, row.height), MealTitle, Meals, Ink);
            Widgets.DrawBoxSolid(new Rect(left + half, row.y + 5f, 1, row.height - 9f), Divider);
            Pair(new Rect(left + half + 10f, row.y, half - 10f, row.height), RawTitle, Raw, Ink);
            if (overSpoilage) Widgets.DrawBoxSolid(new Rect(box.x + 1f, row.yMax,
                box.width - 2f, SpoilRows * Layout.Row), Tint);
            if (Soon != null) { row.y += Layout.Row; Pair(row, SoonTitle, Soon, Low); }
            if (Later != null) { row.y += Layout.Row; Pair(row, LaterTitle, Later, Gold); }
            if (Feed != null) { row.y += Layout.Row; Pair(row, FeedTitle, Feed, FeedColor); }
        }
        finally
        {
            GUI.color = oldColor;
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            Text.WordWrap = oldWrap;
        }
    }
}
