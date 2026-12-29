// Both editions use the same counters and UI. Build the English edition with build.cmd en.
internal static class Lang
{
#if ENGLISH
    public static readonly bool English = true;
#else
    public static readonly bool English = false;
#endif

    public static string Pick(string chinese, string english)
    {
        return English ? english : chinese;
    }
}
