namespace DartsLeaderboard.Web;

public static class HolidaySeason
{
    public static bool IsActive => DateTime.Now.Month is 12 or 1;
}
