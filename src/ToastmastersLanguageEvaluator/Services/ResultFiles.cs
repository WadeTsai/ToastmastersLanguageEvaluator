using System.Text;
using System.Text.RegularExpressions;

namespace ToastmastersLanguageEvaluator.Services;

/// <summary>A Language Evaluation as stored in the day folder.</summary>
public sealed record ResultView(
    string Provider, string Model, DateTime Created,
    string Script, string ScriptPath,
    IReadOnlyList<string> FeedbackFiles,
    string SlidesPath);

/// <summary>
/// File layout (in the day folder; one set per provider and day, "Ask again" replaces it):
///   Gemini_script_20261210.txt
///   Gemini_feedback_20261210_01_Wade.html (one per speaker; the LLM writes Markdown, rendered by FeedbackHtml)
///   Gemini_slides_20261210.html
/// Results saved by earlier versions (LanguageEvaluation_Gemini_HHmmss_*) can still be opened.
/// </summary>
public static class ResultFiles
{
    private static readonly Regex ScriptName =
        new(@"^(?<provider>[A-Za-z]+)_script_(?<date>\d{8})\.txt$", RegexOptions.IgnoreCase);

    private static readonly Regex LegacyScriptName =
        new(@"^LanguageEvaluation_(?<provider>.+)_(?<stamp>\d{6})_script\.txt$", RegexOptions.IgnoreCase);

    /// <summary>True for an evaluation script .txt (as opposed to a speaker's transcript .txt).</summary>
    public static bool IsScriptFile(string fileName) => ScriptName.IsMatch(fileName) || LegacyScriptName.IsMatch(fileName);

    public static ResultView Save(string folder, DateTime created, EvaluationResult r, IReadOnlyDictionary<int, string> speakerNames)
    {
        Directory.CreateDirectory(folder);
        string p = r.Provider, date = created.ToString("yyyyMMdd");

        // A new answer replaces today's result of this provider: drop its old feedback files and deck,
        // so no stale file (a removed speaker, slides of the old script) is left behind.
        foreach (var old in FeedbackFiles(folder, $"{p}_feedback_{date}_*")) File.Delete(old);
        string slidesPath = Path.Combine(folder, $"{p}_slides_{date}.html");
        if (File.Exists(slidesPath)) File.Delete(slidesPath);

        string scriptPath = Path.Combine(folder, $"{p}_script_{date}.txt");
        File.WriteAllText(scriptPath, r.Script, Encoding.UTF8);

        var files = WriteFeedback(folder, $"{p}_feedback_{date}", created, r.Feedback, speakerNames);
        return new ResultView(p, r.Model, created, r.Script, scriptPath, files, slidesPath);
    }

    private static List<string> WriteFeedback(string folder, string prefix, DateTime created,
        IReadOnlyDictionary<int, string> feedback, IReadOnlyDictionary<int, string> speakerNames)
    {
        var files = new List<string>();
        foreach (var (n, markdown) in feedback)
        {
            string name = speakerNames.GetValueOrDefault(n, $"Speaker {n}");
            string path = Path.Combine(folder, $"{prefix}_{n:00}_{SafeFileName(name)}.html");
            File.WriteAllText(path, FeedbackHtml.Render(name, created, markdown), Encoding.UTF8);
            files.Add(path);
        }
        return files;
    }

    /// <summary>
    /// Results saved while the model glued its ===FEEDBACK N=== markers to the text were stored whole
    /// as the script, with no feedback files. Split such a script again (the slides file is kept).
    /// Returns the repaired view, or the same view when nothing needed repair.
    /// </summary>
    public static ResultView RepairUnsplit(ResultView view, IReadOnlyDictionary<int, string> speakerNames)
    {
        var m = ScriptName.Match(Path.GetFileName(view.ScriptPath));
        if (!m.Success || view.FeedbackFiles.Count > 0) return view;

        var parts = LlmService.Split(view.Script);
        if (parts.Feedback.Count == 0 || string.IsNullOrWhiteSpace(parts.Script)) return view;

        string folder = Path.GetDirectoryName(view.ScriptPath)!;
        string prefix = $"{m.Groups["provider"].Value}_feedback_{m.Groups["date"].Value}";
        var files = WriteFeedback(folder, prefix, view.Created, parts.Feedback, speakerNames);
        File.WriteAllText(view.ScriptPath, parts.Script, Encoding.UTF8);
        File.SetLastWriteTime(view.ScriptPath, view.Created); // keep "newer recordings" detection unchanged
        return view with { Script = parts.Script, FeedbackFiles = files };
    }

    /// <summary>The newest evaluation saved in <paramref name="folder"/>, or null.</summary>
    public static ResultView? LoadLatest(string folder)
    {
        if (!Directory.Exists(folder)) return null;
        var scripts = new DirectoryInfo(folder).GetFiles("*_script*.txt").OrderByDescending(f => f.LastWriteTime);
        foreach (var f in scripts)
        {
            string provider, feedbackPattern, slidesPath;
            var m = ScriptName.Match(f.Name);
            if (m.Success)
            {
                provider = m.Groups["provider"].Value;
                string date = m.Groups["date"].Value;
                feedbackPattern = $"{provider}_feedback_{date}_*";
                slidesPath = Path.Combine(folder, $"{provider}_slides_{date}.html");
            }
            else if ((m = LegacyScriptName.Match(f.Name)).Success)
            {
                provider = m.Groups["provider"].Value;
                string prefix = f.FullName[..^"_script.txt".Length];
                feedbackPattern = Path.GetFileName(prefix) + "_feedback_*";
                slidesPath = prefix + "_slides.html";
            }
            else continue;

            var files = FeedbackFiles(folder, feedbackPattern).Order().ToList();
            return new ResultView(provider, "", f.LastWriteTime, File.ReadAllText(f.FullName), f.FullName, files, slidesPath);
        }
        return null;
    }

    /// <summary>Feedback files matching the pattern: .html, or .md from versions before 2026-12-11.</summary>
    private static IEnumerable<string> FeedbackFiles(string folder, string pattern) =>
        Directory.GetFiles(folder, pattern).Where(f =>
            f.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".md", StringComparison.OrdinalIgnoreCase));

    public static string SafeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c)).Trim();
    }
}
