// Minimal self-contained test runner (no NUnit on this machine; Mono base profile only).
using System;
using System.Collections.Generic;
using System.Reflection;

namespace NavLink.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    public sealed class AssertFailed : Exception
    {
        public AssertFailed(string m) : base(m) { }
    }

    public static class Assert
    {
        public static void True(bool c, string what) { if (!c) throw new AssertFailed("expected true: " + what); }
        public static void False(bool c, string what) { if (c) throw new AssertFailed("expected false: " + what); }
        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!object.Equals(expected, actual))
                throw new AssertFailed(what + ": expected <" + expected + "> got <" + actual + ">");
        }
        public static void NotNull(object o, string what) { if (o == null) throw new AssertFailed("expected non-null: " + what); }
        public static void Null(object o, string what) { if (o != null) throw new AssertFailed("expected null: " + what); }
    }

    public static class Runner
    {
        public static string SpecDir;

        public static int Main(string[] args)
        {
            SpecDir = args.Length > 0 ? args[0] : "../spec";
            string filter = args.Length > 1 ? args[1] : null;
            int pass = 0, fail = 0;
            List<string> failures = new List<string>();
            foreach (Type t in typeof(Runner).Assembly.GetTypes())
            {
                foreach (MethodInfo m in t.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) continue;
                    string name = t.Name + "." + m.Name;
                    if (filter != null && name.IndexOf(filter, StringComparison.Ordinal) < 0) continue;
                    try { m.Invoke(null, null); pass++; Console.WriteLine("PASS " + name); }
                    catch (TargetInvocationException e)
                    {
                        fail++;
                        string msg = name + ": " + e.InnerException.GetType().Name + ": " + e.InnerException.Message;
                        if (!(e.InnerException is AssertFailed)) msg += "\n" + e.InnerException.StackTrace;
                        failures.Add(msg);
                        Console.WriteLine("FAIL " + msg);
                    }
                }
            }
            Console.WriteLine();
            Console.WriteLine("C# tests: " + pass + " passed, " + fail + " failed");
            return fail == 0 ? 0 : 1;
        }
    }
}
