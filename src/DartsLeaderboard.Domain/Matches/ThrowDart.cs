namespace DartsLeaderboard.Domain.Matches;

public sealed class ThrowDart
{
    private ThrowDart() { }

    internal ThrowDart(int ordinal, DartZone zone)
    {
        Ordinal = ordinal;
        Sector = zone.Sector;
        Ring = zone.Ring;
    }

    public int Id { get; private set; }
    public int ThrowId { get; private set; }
    public int Ordinal { get; private set; }
    public int? Sector { get; private set; }
    public DartRing Ring { get; private set; }
}
