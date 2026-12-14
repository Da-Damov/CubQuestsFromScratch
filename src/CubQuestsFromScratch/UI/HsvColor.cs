using System;
using Avalonia.Media;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// HSV по формуле hexToHsv()/hsvToHex() из desktop-HTML (якорь setPick/refreshPicker/cpMove).
/// </summary>
public readonly record struct HsvColor(double H, double S, double V)
{
    /// <summary>Разбор #RRGGBB в H/S/V (hue=0 при s=0 или v=0).</summary>
    public static HsvColor FromHex(string hex)
    {
        var c = Themes.ParseColor(hex);
        var r = c.R / 255.0;
        var g = c.G / 255.0;
        var b = c.B / 255.0;
        var mx = Math.Max(r, Math.Max(g, b));
        var mn = Math.Min(r, Math.Min(g, b));
        var d = mx - mn;
        double h = 0;
        if (d > 0)
        {
            if (mx == r)
            {
                h = ((g - b) / d) % 6;
            }
            else if (mx == g)
            {
                h = (b - r) / d + 2;
            }
            else
            {
                h = (r - g) / d + 4;
            }

            h *= 60;
            if (h < 0)
            {
                h += 360;
            }
        }

        return new HsvColor(h, mx == 0 ? 0 : d / mx, mx);
    }

    /// <summary>Hex в H/S/V с сохранением hue: setPick() из HTML.</summary>
    public static HsvColor FromHexPreserving(HsvColor current, string hex)
    {
        var n = FromHex(hex);
        if (n.S == 0)
        {
            n = n with { H = current.H };
        }

        if (n.V == 0)
        {
            n = n with { H = current.H, S = current.S > 0 ? current.S : 1 };
        }

        return n;
    }

    /// <summary>#RRGGBB из H/S/V (hsvToHex() из HTML).</summary>
    public static string ToHex(HsvColor hsv)
    {
        var c = hsv.V * hsv.S;
        var x = c * (1 - Math.Abs((hsv.H / 60) % 2 - 1));
        var m = hsv.V - c;
        double r = 0, g = 0, b = 0;
        if (hsv.H < 60)
        {
            r = c; g = x; b = 0;
        }
        else if (hsv.H < 120)
        {
            r = x; g = c; b = 0;
        }
        else if (hsv.H < 180)
        {
            r = 0; g = c; b = x;
        }
        else if (hsv.H < 240)
        {
            r = 0; g = x; b = c;
        }
        else if (hsv.H < 300)
        {
            r = x; g = 0; b = c;
        }
        else
        {
            r = c; g = 0; b = x;
        }

        static string To(byte v) => v.ToString("X2", System.Globalization.CultureInfo.InvariantCulture);
        return $"#{To((byte)Math.Round((r + m) * 255))}{To((byte)Math.Round((g + m) * 255))}{To((byte)Math.Round((b + m) * 255))}";
    }
}
