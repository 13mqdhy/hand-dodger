using UnityEngine;

namespace HandDodger
{
    /// <summary>
    /// ART BIBLE - "Neon Void"
    /// Style : stylised faceted low-poly space; everything that matters glows, the void stays dark.
    /// Mood  : cool key light from ahead, magenta rim from behind, deep blue-black shadows.
    /// Every colour in the game comes from this file.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Void     = Hex("060818"); // background, fog
        public static readonly Color Deep     = Hex("0E1433"); // distant rocks, UI panels
        public static readonly Color HullDark = Hex("1B2140"); // ship hull
        public static readonly Color Hull     = Hex("3A4570"); // light hull trim
        public static readonly Color Cyan     = Hex("22E1FF"); // player: ship, bullets, shield
        public static readonly Color Magenta  = Hex("FF3D9A"); // hazard: medium rocks
        public static readonly Color Violet   = Hex("8B5CFF"); // hazard: large rocks, planet
        public static readonly Color Ember    = Hex("FF7A3D"); // hazard: small fast rocks
        public static readonly Color Gold     = Hex("FFD84A"); // accent: score, energy cores
        public static readonly Color KeyLight = Hex("CFE6FF"); // main light tint
        public static readonly Color White    = Hex("EAF6FF"); // stars, flashes

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }

        /// <summary>Linear HDR colour for emission / glow (values above 1 make Bloom fire).</summary>
        public static Color Hdr(Color c, float intensity)
        {
            Color l = c.linear;
            return new Color(l.r * intensity, l.g * intensity, l.b * intensity, 1f);
        }

        public static Color WithAlpha(Color c, float a)
        {
            return new Color(c.r, c.g, c.b, a);
        }
    }
}
