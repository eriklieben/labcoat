using System.Text;

namespace Labcoat;

/// <summary>
/// The projects an Aspire AppHost runs through <c>builder.AddDotnetProject("api", "../Api/Api.csproj")</c> (Aspire 17's
/// project resources): unlike <c>AddProject&lt;Projects.Api&gt;</c>, they are no ProjectReference of the AppHost, so the
/// paths are read from its C# files. Only a path written as a string literal is found (not a variable, a constant or an
/// interpolated string); a file-based app (<c>.cs</c>) is left out, as its folder may be the whole repository.
/// </summary>
internal static class DotnetProjectResources
{
    private const string Call = "AddDotnetProject";
    private static readonly string[] ProjectExtensions = [".csproj", ".fsproj", ".vbproj"];

    /// <summary>The full paths of the project files the C# files in <paramref name="appHostDir"/> pass to AddDotnetProject.</summary>
    public static List<string> Of(string appHostDir)
    {
        var projects = new List<string>();
        foreach (var file in SourceFiles(appHostDir))
        {
            string text;
            try { text = File.ReadAllText(file); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; /* unreadable: skip it */ }
            foreach (var path in Paths(text))
                if (Resolve(appHostDir, path) is { } project && !projects.Any(p => string.Equals(p, project, PathUtil.Comparison))) projects.Add(project);
        }
        return projects;
    }

    /// <summary>The path arguments (as written, unescaped) of the AddDotnetProject calls in C# source.</summary>
    internal static IEnumerable<string> Paths(string source)
    {
        for (var at = source.IndexOf(Call, StringComparison.Ordinal); at >= 0; at = source.IndexOf(Call, at + Call.Length, StringComparison.Ordinal))
        {
            var open = at + Call.Length;
            while (open < source.Length && char.IsWhiteSpace(source[open])) open++;
            if (open < source.Length && source[open] == '(' && PathArgument(Arguments(source, open + 1)) is { } arg && StringLiteral(arg) is { } path)
                yield return path;
        }
    }

    /// <summary>The `path:` argument, else the second one when it isn't a named argument.</summary>
    private static string? PathArgument(List<string> args)
    {
        var named = args.FirstOrDefault(a => a.StartsWith("path", StringComparison.Ordinal) && a[4..].TrimStart().StartsWith(':'));
        if (named is not null) return named[(named.IndexOf(':') + 1)..].Trim();
        return args.Count > 1 && !IsNamed(args[1]) ? args[1] : null;
    }

    /// <summary>The top-level arguments of a call, from just after its "(" to the matching ")".</summary>
    private static List<string> Arguments(string source, int start)
    {
        var args = new List<string>();
        var current = new StringBuilder();
        var depth = 0;
        var i = start;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '"')
            {
                var end = EndOfString(source, i);
                current.Append(source, i, end - i);
                i = end;
                continue;
            }
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}')
            {
                if (depth == 0) break;
                depth--;
            }
            else if (c == ',' && depth == 0)
            {
                args.Add(current.ToString().Trim());
                current.Clear();
                i++;
                continue;
            }
            current.Append(c);
            i++;
        }
        args.Add(current.ToString().Trim());
        return args;
    }

    /// <summary>The index after the string literal whose opening quote is at <paramref name="quote"/> (verbatim when preceded by @).</summary>
    private static int EndOfString(string source, int quote)
    {
        var verbatim = quote > 0 && source[quote - 1] == '@';
        var i = quote + 1;
        while (i < source.Length)
        {
            var c = source[i];
            if (c == '\\' && !verbatim) i += 2;                                              // an escaped character
            else if (c != '"') i++;
            else if (verbatim && i + 1 < source.Length && source[i + 1] == '"') i += 2;       // "" in a verbatim string
            else return i + 1;
        }
        return source.Length;
    }

    private static bool IsNamed(string arg)
    {
        var colon = arg.IndexOf(':');
        return colon > 0 && arg[..colon].Trim().All(c => char.IsLetterOrDigit(c) || c == '_');
    }

    /// <summary>The value of a plain ("...") or verbatim (@"...") string literal; null for anything else.</summary>
    private static string? StringLiteral(string arg)
    {
        if (arg.Length >= 3 && arg[0] == '@' && arg[1] == '"' && arg[^1] == '"') return arg[2..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
        if (arg.Length < 2 || arg[0] != '"' || arg[^1] != '"' || arg.StartsWith("\"\"\"", StringComparison.Ordinal)) return null;
        var value = new StringBuilder();
        var escaped = false;
        foreach (var c in arg.AsSpan(1, arg.Length - 2))
        {
            if (c == '\\' && !escaped) { escaped = true; continue; }
            value.Append(c);
            escaped = false;
        }
        return value.ToString();
    }

    /// <summary>The project file a path names: the file itself, or the one project in a directory; relative to the AppHost.</summary>
    private static string? Resolve(string appHostDir, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var full = Path.GetFullPath(Path.Combine(appHostDir, path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
        if (ProjectExtensions.Any(e => full.EndsWith(e, StringComparison.OrdinalIgnoreCase))) return full;
        if (!Directory.Exists(full)) return null; // a file-based app (.cs) or a path that doesn't exist
        try
        {
            var inDir = Directory.EnumerateFiles(full).Where(f => ProjectExtensions.Any(e => f.EndsWith(e, StringComparison.OrdinalIgnoreCase))).Take(2).ToList();
            return inDir.Count == 1 ? inDir[0] : null; // Aspire requires exactly one, too
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; /* unreadable folder */ }
    }

    /// <summary>The C# files of the AppHost, without bin and obj.</summary>
    private static IEnumerable<string> SourceFiles(string appHostDir)
    {
        var pending = new Stack<string>([appHostDir]);
        while (pending.TryPop(out var dir))
        {
            string[] files, dirs;
            try
            {
                files = Directory.GetFiles(dir, "*.cs");
                dirs = Directory.GetDirectories(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; /* unreadable folder: skip it */ }
            foreach (var f in files) yield return f;
            foreach (var d in dirs)
            {
                var name = Path.GetFileName(d);
                if (name is not ("bin" or "obj" or "node_modules") && !name.StartsWith('.')) pending.Push(d);
            }
        }
    }
}
