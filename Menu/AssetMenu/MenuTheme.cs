/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;

namespace iiMenu.Menu
{
    internal enum ThemeId { Original, Untitled, Hamburbur, Sakura }

    internal static class MenuTheme
    {
        internal const string Key = "Change Menu Theme";
        internal static ThemeId Selected { get; private set; }
        internal static string Preference => Selected.ToString();
        static readonly string[] Names =
        {
            "OG", "Blue Magenta", "Dark Mode", "Strobe", "Kman", "Rainbow", "Cone",
            "Player Material", "Lava", "Rock", "Ice", "Water", "Minty", "Pink", "Purple",
            "Magenta Cyan", "Red Fade", "Orange Fade", "Yellow Fade", "Green Fade", "Blue Fade",
            "Purple Fade", "Magenta Fade", "Banana", "Pride", "Trans", "MLM", "Steal (old)",
            "Silence", "Transparent", "King", "Scoreboard", "Scoreboard (banned)", "Rift",
            "Blurple Dark", "ShibaGT Gold", "ShibaGT Genesis", "Wyvern", "Steal (new)", "USA",
            "Watch", "AZ Menu", "ImGUI", "Clean Dark", "Discord Light", "The Hub", "Epileptic",
            "Discord Blurple", "VS Zero", "Weed", "Pastel Rainbow", "Rift Light", "Rose",
            "Tenacity", "e621", "Catppuccin Mocha", "Rexon", "Tenacity (Minecraft)", "Mint Blue",
            "Pink Blood", "Purple Fire", "Deep Ocean", "Bad Apple", "Coolkidd", "Old ShibaGT RGB",
            "Old-ish ShibaGT RGB", "Halloween", "October", "poopooVR", "Christmas"
        };

        internal static int Normalize(int id) => id >= 1 && id <= Names.Length ? id : 1;

        internal static void Set(ThemeId theme)
        {
            Selected = theme;
            Buttons.GetIndex(Key).overlapText = "Themes";
        }

        internal static void Restore(string value, bool asset, int palette)
        {
            if (!Enum.TryParse(value, true, out ThemeId theme) || !Enum.IsDefined(typeof(ThemeId), theme))
                theme = ThemeId.Original;
            Main.themeType = theme == ThemeId.Original ? Normalize(palette) : 1;
            RebornLayout.SelectAssetMenu(asset || theme != ThemeId.Original, theme);
        }

        internal static int Count => Names.Length + (int)ThemeId.Sakura;
        internal static int Index => Selected != ThemeId.Original ? (int)Selected :
            Main.themeType == 1 ? 0 : Normalize(Main.themeType) + 2;
        internal static int Palette(int index) => index <= 3 ? 1 : index - 2;
        internal static string Name(int index) => index >= 1 && index <= 3 ? ((ThemeId)index).ToString() : Names[Palette(index)-1];

        internal static void Cycle(bool forward) => Select((Index + (forward ? 1 : Count-1)) % Count);
        internal static void Select(int position)
        {
            const int added = (int)ThemeId.Sakura;
            if (position > 0 && position <= added)
            {
                Main.themeType = 1;
                RebornLayout.SelectAssetMenu(true, (ThemeId)position);
            }
            else
            {
                Main.themeType = position == 0 ? 1 : position - added + 1;
                Set(ThemeId.Original);
            }
            Main.pageOffset = 0;
        }
    }
}
