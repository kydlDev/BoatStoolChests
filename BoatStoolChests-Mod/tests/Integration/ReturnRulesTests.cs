// ReturnRulesTests.cs - checks return values: no literal true / false, no generated names, no bare log blocks.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BoatStoolChests.Tests.Common;

namespace BoatStoolChests.Tests.Integration;

/// <summary>
///     PROJECT_RULES 8 (no bare true / false: a method returns the check that it finished in the expected state) and
///     D-008 of the 2026-12 wave (user 2026-12-08: the returnedAt&lt;N&gt; temporaries and the bare { } blocks that
///     add_method_logging.py left get real names and go). Only a Harmony Prefix may return a literal: there the bool
///     tells Harmony whether the game's own method runs. Read on the code only (comments and strings blanked).
/// </summary>
[TestFixture]
public class ReturnRulesTests
{
    private static readonly Regex LiteralReturn = new(@"\breturn\s+(true|false)\s*;");
    private static readonly Regex GeneratedName = new(@"\breturnedAt\d*\b");

    private static readonly Regex MethodStart = new(@"^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|private|internal|protected|"
                                                    + @"static|override|virtual|async|sealed|new|extern|unsafe)\s+)+"
                                                    + @"[\w<>\[\],.? ]+?\s+(\w+)\s*(?:<[^>]*>)?\s*\(");

    private static readonly Regex LogGuard = new(@"^\s*if \((RuleLog\.IsOn\(\)|ModLog\.DebugOn|RuleLog\.On)\)\s*$");

    private static IEnumerable<string> SourceFiles()
    {
        return Directory.GetFiles(TestPaths.Src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj)/"));
    }

    /// <summary>
    ///     The lines (1-based) of <paramref name="code" /> that return a literal outside a Harmony Prefix.
    /// </summary>
    internal static List<int> LiteralReturnLines(string code)
    {
        var found = new List<int>();
        string[] lines = CodeText.Of(code).Split('\n');
        string method = string.Empty;
        bool prefixAttribute = false, methodIsPrefix = false;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains("[HarmonyPrefix"))
            {
                prefixAttribute = true;
            }

            Match m = MethodStart.Match(lines[i]);
            if (m.Success)
            {
                method = m.Groups[1].Value;
                methodIsPrefix = prefixAttribute || method == "Prefix";
                prefixAttribute = false;
            }

            if (LiteralReturn.IsMatch(lines[i]) && !methodIsPrefix)
            {
                found.Add(i + 1);
            }
        }

        return found;
    }

    /// <summary>
    ///     The lines (1-based) of bare { } blocks that hold only a log guard and a return (the line before the '{' ends
    ///     a statement or a block, so the braces are not the body of an if / for / while / using / lock / try).
    /// </summary>
    internal static List<int> BareLogBlockLines(string code)
    {
        var found = new List<int>();
        string[] lines = CodeText.Of(code).Replace("\r", string.Empty).Split('\n');
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Trim() != "{" || !EndsStatement(PreviousCodeLine(lines, i)))
            {
                continue;
            }

            int close = BlockEnd(lines, i);
            string[] body = lines.Skip(i + 1).Take(close - i - 1).Where(l => l.Trim().Length > 0).ToArray();
            bool logThenReturn = body.Length >= 2 && LogGuard.IsMatch(body[0]) &&
                                 body[body.Length - 1].Trim().StartsWith("return", StringComparison.Ordinal);
            if (logThenReturn)
            {
                found.Add(i + 1);
            }
        }

        return found;
    }

    private static string PreviousCodeLine(string[] lines, int i)
    {
        int k = i - 1;
        while (k > 0 && lines[k].Trim().Length == 0)
        {
            k--;
        }

        return lines[k].TrimEnd();
    }

    private static bool EndsStatement(string line)
    {
        return line.EndsWith(";") || line.EndsWith("{") || line.EndsWith("}");
    }

    private static int BlockEnd(string[] lines, int open)
    {
        int depth = 0;
        for (int j = open; j < lines.Length; j++)
        {
            depth += lines[j].Count(c => c == '{') - lines[j].Count(c => c == '}');
            if (depth == 0)
            {
                return j;
            }
        }

        return lines.Length - 1;
    }

    [TestCase("bool A() { return true; }", 1)]
    [TestCase("bool A()\n{\n    return false;\n}", 1)]
    [TestCase("bool A() { return x == 4; }", 0)]
    [TestCase("bool A() { return trueValue; }", 0)]
    [TestCase("// return true;\nbool A() { return ok; }", 0)]
    [TestCase("string A() { return \"return true;\"; }", 0)]
    [TestCase("static bool Prefix(ref int x)\n{\n    return false;\n}", 0)]
    [TestCase("[HarmonyPrefix]\nstatic bool Skip(ref int x)\n{\n    return false;\n}", 0)]
    [TestCase("static bool Prefix()\n{\n    return false;\n}\nstatic bool Other()\n{\n    return true;\n}", 1)]
    public void LiteralReturnDetector_FindsWhatItShould(string code, int expected)
    {
        Assert.That(LiteralReturnLines(code), Has.Count.EqualTo(expected));
    }

    [TestCase(
        "int A()\n{\n    int x = 1;\n    {\n        if (RuleLog.IsOn())\n        {\n            Log(x);\n        }\n\n"
        + "        return x;\n    }\n}", 1)]
    [TestCase(
        "int A()\n{\n    if (ok)\n    {\n        if (RuleLog.IsOn())\n        {\n            Log(1);\n        }\n\n"
        + "        return 1;\n    }\n}", 0)]
    [TestCase(
        "int A()\n{\n    if (ok)\n    {\n        if (RuleLog.IsOn())\n        {\n            Log(1);\n        }\n\n"
        + "        return 1;\n    }\n\n    {\n        DoSomething();\n        return 2;\n    }\n}", 0)]
    public void BareLogBlockDetector_FindsWhatItShould(string code, int expected)
    {
        Assert.That(BareLogBlockLines(code), Has.Count.EqualTo(expected));
    }

    [Test]
    public void NoMethod_ReturnsALiteralTrueOrFalse()
    {
        var bad = new List<string>();
        foreach (string f in SourceFiles())
        {
            bad.AddRange(LiteralReturnLines(File.ReadAllText(f)).Select(n => $"{Path.GetFileName(f)}:{n}"));
        }

        Assert.That(bad, Is.Empty,
            "return the check of the expected end state (PROJECT_RULES 8), not a literal; only a Harmony Prefix may");
    }

    [Test]
    public void NoGeneratedReturnNames()
    {
        var bad = new List<string>();
        foreach (string f in SourceFiles())
        {
            string[] lines = CodeText.Of(File.ReadAllText(f)).Split('\n');
            bad.AddRange(Enumerable.Range(0, lines.Length).Where(i => GeneratedName.IsMatch(lines[i]))
                .Select(i => $"{Path.GetFileName(f)}:{i + 1}"));
        }

        Assert.That(bad, Is.Empty, "returnedAt<N> is a generated name: name the value after what it holds (D-008)");
    }

    [Test]
    public void NoBareBlock_HoldsOnlyALogAndAReturn()
    {
        var bad = new List<string>();
        foreach (string f in SourceFiles())
        {
            bad.AddRange(BareLogBlockLines(File.ReadAllText(f)).Select(n => $"{Path.GetFileName(f)}:{n}"));
        }

        Assert.That(bad, Is.Empty, "a bare { } around a log and a return says nothing: remove the braces (D-008)");
    }
}
