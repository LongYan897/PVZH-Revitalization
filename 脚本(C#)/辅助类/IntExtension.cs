namespace Pack;

public static class IntExtension
{
    public static bool In(this int value, int min, int max)
    {
        return value >= min && value <= max;
    }
}
