#:package Microsoft.CodeAnalysis.CSharp@4.14.0

// Parses every C# script under the given roots and reports syntax errors.
// Parse-only: no Unity assemblies are needed, so semantic errors (unknown types,
// missing members) are not detected. Each file is parsed with and without the
// common Unity defines so code in both branches of `#if UNITY_EDITOR` is checked.
// LanguageVersion matches Unity's compiler (C# 9). Using C# 10+ features is a
// compile-time error in Roslyn, not a parse error, so it is not reported here.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

var roots = args.Length > 0 ? args : ["Assets"];
string[][] defineSets = [[], ["UNITY_EDITOR", "DEBUG", "UNITY_INCLUDE_TESTS"]];

var files = roots
    .Where(Directory.Exists)
    .SelectMany(root => Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
    .Order(StringComparer.Ordinal)
    .ToList();

var errorCount = 0;
foreach (var file in files)
{
    var text = File.ReadAllText(file);
    var reported = new HashSet<string>();
    foreach (var defines in defineSets)
    {
        var options = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: defines);
        var tree = CSharpSyntaxTree.ParseText(text, options, path: file);
        foreach (var diagnostic in tree.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error))
        {
            var span = diagnostic.Location.GetLineSpan();
            var line = span.StartLinePosition.Line + 1;
            var column = span.StartLinePosition.Character + 1;
            var message = diagnostic.GetMessage();
            if (!reported.Add($"{line}:{column}:{diagnostic.Id}"))
                continue;

            errorCount++;
            Console.WriteLine($"::error file={file},line={line},col={column}::{diagnostic.Id}: {message}");
            Console.WriteLine($"{file}({line},{column}): error {diagnostic.Id}: {message}");
        }
    }
}

Console.WriteLine($"Checked {files.Count} file(s), found {errorCount} syntax error(s).");
return errorCount == 0 ? 0 : 1;
