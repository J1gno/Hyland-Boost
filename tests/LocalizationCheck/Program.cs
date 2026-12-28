// Run: dotnet run --project tests/LocalizationCheck
// Needs no game install. Fails if a language is not loaded, misses a key, or has different {0} placeholders than English.
using System;
using System.Linq;
using System.Text.RegularExpressions;
using HylandBoost.Localization;

int failures = 0;
void Fail(string message) { Console.WriteLine("FAIL " + message); failures++; }
static string Placeholders(string s) =>
    string.Join(",", Regex.Matches(s, @"\{\d+[^}]*\}").Select(m => m.Value).Distinct().OrderBy(x => x));

var tables = LocalizationTables.AllTables;
if (tables.Count != 8) Fail($"expected 8 languages, got {tables.Count}");
foreach (var (lang, table) in tables)
    if (table == null) Fail($"{lang}: table is null");

if (failures == 0)
{
    var en = tables["en"];
    foreach (var (lang, table) in tables)
    {
        foreach (string key in en.Keys.Except(table.Keys)) Fail($"{lang}: missing {key}");
        foreach (string key in table.Keys.Except(en.Keys)) Fail($"{lang}: unknown {key}");
        foreach (string key in en.Keys.Intersect(table.Keys))
            if (Placeholders(en[key]) != Placeholders(table[key])) Fail($"{lang}: placeholders differ in {key}");
    }
}

Console.WriteLine(failures == 0 ? "PASS" : $"{failures} failure(s)");
return failures == 0 ? 0 : 1;
