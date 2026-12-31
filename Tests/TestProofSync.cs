using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Wivuu.Sprog;

/// <summary>
/// Checks that proofs/sync.json covers every function in Sprog/, and that neither
/// the function nor its F* model has changed since they were last compared
/// </summary>
public class TestProofSync
{
    /// <param name="CSharp">Hash of the function, ignoring whitespace and comments</param>
    /// <param name="Model">F* definitions that model the function</param>
    /// <param name="FStar">Hash of those definitions, ignoring whitespace and comments</param>
    /// <param name="NotModelled">Reason for having no model</param>
    record Entry(string CSharp, string[]? Model, string? FStar, string? NotModelled);

    static readonly string Root = FindRoot();

    static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Sprog.sln")))
            dir = dir.Parent;

        return dir?.FullName ?? throw new DirectoryNotFoundException("Sprog.sln not found");
    }

    [Fact]
    public void TestProofsMatchCode()
    {
        var functions = Directory
            .GetFiles(Path.Combine(Root, "Sprog"), "*.cs")
            .SelectMany(file => CSharpFunctions(File.ReadAllText(file)))
            .ToDictionary(f => f.Name, f => f.Hash);

        var models = Directory
            .GetFiles(Path.Combine(Root, "proofs"), "*.fst")
            .SelectMany(file => FStarDefinitions(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)))
            .ToDictionary(d => d.Name, d => d.Text);

        var entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(
            File.ReadAllText(Path.Combine(Root, "proofs", "sync.json")),
            JsonSerializerOptions.Web)!;

        var verified = File.ReadAllText(Path.Combine(Root, "proofs", "verify.sh"));
        var problems = new List<string>();

        foreach (var (name, hash) in functions)
        {
            if (!entries.TryGetValue(name, out var entry))
                problems.Add($"{name}: no entry. Prove it, or add a \"notModelled\" reason. Its \"csharp\" is \"{hash}\"");
            else if (entry.CSharp != hash)
                problems.Add($"{name}: the C# changed. Compare it with {Describe(entry)}, then set \"csharp\" to \"{hash}\"");
        }

        foreach (var (name, entry) in entries)
        {
            if (!functions.ContainsKey(name))
                problems.Add($"{name}: not found in Sprog/. Remove or rename the entry");

            if (string.IsNullOrWhiteSpace(entry.NotModelled) == (entry.Model is not { Length: > 0 }))
            {
                problems.Add($"{name}: needs either \"model\" or \"notModelled\"");
                continue;
            }

            foreach (var model in entry.Model ?? [])
            {
                if (!models.ContainsKey(model))
                    problems.Add($"{name}: {model} not found in proofs/");

                var module = model.Split('.')[^2];
                if (!Regex.IsMatch(verified, $@"\b{module}\b"))
                    problems.Add($"{name}: {model} is not checked, because verify.sh doesn't list its module");
            }

            if (entry.Model?.All(models.ContainsKey) == true)
            {
                var hash = Hash(entry.Model.Select(model => models[model]));
                if (entry.FStar != hash)
                    problems.Add($"{name}: the F* changed. Compare {Describe(entry)} with the C#, then set \"fstar\" to \"{hash}\"");
            }
        }

        Assert.True(problems.Count == 0,
            "proofs/sync.json is out of date (see AGENTS.md):\n" + string.Join("\n", problems));
    }

    static string Describe(Entry entry) =>
        entry.Model is { } model
        ? string.Join(", ", model)
        : $"the reason it isn't modelled (\"{entry.NotModelled}\")";

    static string Hash(IEnumerable<string> tokens) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', tokens))))[..16];

    /// <summary>
    /// Every member with a body: methods, constructors, operators, indexers and
    /// computed properties
    /// </summary>
    static IEnumerable<(string Name, string Hash)> CSharpFunctions(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();

        foreach (var member in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
        {
            var name = member switch
            {
                MethodDeclarationSyntax m             => $"{m.Identifier}{m.TypeParameterList}({Parameters(m.ParameterList)})",
                ConstructorDeclarationSyntax c        => $"{c.Identifier}({Parameters(c.ParameterList)})",
                ConversionOperatorDeclarationSyntax o => $"{o.ImplicitOrExplicitKeyword} {o.Type}({Parameters(o.ParameterList)})",
                OperatorDeclarationSyntax o           => $"{o.OperatorToken}({Parameters(o.ParameterList)})",
                IndexerDeclarationSyntax i            => $"this[{Parameters(i.ParameterList)}]",
                PropertyDeclarationSyntax p when !IsAutoProperty(p) => $"{p.Identifier}",
                _ => null
            };

            if (name != null)
            {
                var type = member.Ancestors().OfType<TypeDeclarationSyntax>().First().Identifier;
                yield return ($"{type}.{name}", Hash(member.DescendantTokens().Select(t => t.Text)));
            }
        }
    }

    static bool IsAutoProperty(PropertyDeclarationSyntax property) =>
        property.AccessorList?.Accessors.All(a => a.Body == null && a.ExpressionBody == null) == true;

    static string Parameters(BaseParameterListSyntax list) =>
        string.Join(", ", list.Parameters.Select(p => $"{p.Modifiers} {p.Type}".Trim()));

    /// <summary>
    /// Top-level definitions, which start in the first column and run until the
    /// next line that does
    /// </summary>
    static IEnumerable<(string Name, string Text)> FStarDefinitions(string module, string source)
    {
        foreach (var block in Regex.Split(WithoutFStarComments(source), @"^(?=\S)", RegexOptions.Multiline))
        {
            var name = Regex.Match(block, @"^(?:let(?:\s+rec)?|type)\s+(\w+'*)");

            if (name.Success)
                yield return ($"{module}.{name.Groups[1].Value}", Regex.Replace(block, @"\s+", " ").Trim());
        }
    }

    /// <summary>
    /// Remove line comments and (possibly nested) block comments
    /// </summary>
    static string WithoutFStarComments(string source)
    {
        var result = new StringBuilder();
        var depth  = 0;

        for (var i = 0; i < source.Length; ++i)
        {
            var rest = source.AsSpan(i);

            if (rest.StartsWith("(*"))
            {
                ++depth;
                ++i;
            }
            else if (depth > 0)
            {
                if (rest.StartsWith("*)"))
                {
                    --depth;
                    ++i;
                }
            }
            else if (rest.StartsWith("//"))
            {
                var end = rest.IndexOf('\n');
                i = end < 0 ? source.Length : i + end - 1;
            }
            else
                result.Append(source[i]);
        }

        return result.ToString();
    }
}
