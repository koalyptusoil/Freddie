static class TestAssert
{
    public static void Check(bool passed, string description)
    {
        if (!passed) throw new Exception(description);
        Console.WriteLine("PASS  " + description);
    }
}
