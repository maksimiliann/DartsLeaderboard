namespace DartsLeaderboard.Web.Components.Pages;

public static class ThrowHeatmapColor
{
    public const string LegendGradient =
        "linear-gradient(to top, rgb(0, 0, 255) 0%, rgb(0, 255, 255) 25%, rgb(0, 255, 0) 50%, rgb(255, 255, 0) 75%, rgb(255, 0, 0) 100%)";

    private static readonly (double T, int R, int G, int B)[] Stops =
    [
        (0, 0, 0, 255),
        (0.25, 0, 255, 255),
        (0.5, 0, 255, 0),
        (0.75, 255, 255, 0),
        (1, 255, 0, 0)
    ];

    public static string? For(int count, int min, int max)
    {
        if (count <= 0)
        {
            return null;
        }

        if (max == min)
        {
            return "rgb(255, 0, 0)";
        }

        var t = Math.Clamp((count - min) / (double)(max - min), 0, 1);
        for (var index = 1; index < Stops.Length; index++)
        {
            if (t > Stops[index].T && index < Stops.Length - 1)
            {
                continue;
            }

            var from = Stops[index - 1];
            var to = Stops[index];
            var span = to.T - from.T;
            var local = span == 0 ? 0 : (t - from.T) / span;
            var r = (int)Math.Round(from.R + (to.R - from.R) * local);
            var g = (int)Math.Round(from.G + (to.G - from.G) * local);
            var b = (int)Math.Round(from.B + (to.B - from.B) * local);
            return $"rgb({r}, {g}, {b})";
        }

        return "rgb(255, 0, 0)";
    }
}
