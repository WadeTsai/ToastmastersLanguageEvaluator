using System.Net;
using Markdig;

namespace ToastmastersLanguageEvaluator.Services;

/// <summary>
/// Turns one speaker's feedback (Markdown from the LLM) into a self-contained HTML page that opens in any
/// browser and can be sent to the speaker or printed.
/// </summary>
public static class FeedbackHtml
{
    // Pipe tables ("| What you said | A native speaker would say | Why |"), emphasis extras, auto links, etc.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .DisableHtml() // the LLM's answer is untrusted: never pass raw HTML/script through
        .Build();

    public static string Render(string speakerName, DateTime date, string markdown)
    {
        string body = Markdown.ToHtml(markdown, Pipeline);
        string name = WebUtility.HtmlEncode(speakerName);
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Language feedback for {{name}}</title>
            <style>
              :root { --ink:#1d2330; --muted:#5b6474; --line:#d9dee7; --accent:#772432; --blue:#004165; --bg:#f6f7f9; --card:#fff; }
              * { box-sizing: border-box; }
              body { margin:0; background:var(--bg); color:var(--ink);
                     font: 17px/1.6 "Segoe UI", system-ui, -apple-system, sans-serif; }
              .page { max-width: 920px; margin: 32px auto; background: var(--card); padding: 40px 48px;
                      border-radius: 12px; box-shadow: 0 2px 14px rgba(0,0,0,.08); }
              header { border-bottom: 3px solid var(--accent); padding-bottom: 14px; margin-bottom: 24px; }
              header h1 { margin: 0; color: var(--blue); font-size: 1.9em; }
              header p { margin: 4px 0 0; color: var(--muted); }
              h1, h2, h3 { color: var(--blue); line-height: 1.3; }
              h2 { margin-top: 1.8em; border-bottom: 1px solid var(--line); padding-bottom: 4px; }
              table { border-collapse: collapse; width: 100%; margin: 16px 0; font-size: .95em; }
              th, td { border: 1px solid var(--line); padding: 8px 10px; text-align: left; vertical-align: top; }
              th { background: var(--blue); color: #fff; }
              tr:nth-child(even) td { background: #f3f6fa; }
              td:first-child { color: #9b2c2c; }
              td:nth-child(2) { color: #1f6f3f; font-weight: 600; }
              blockquote { margin: 12px 0; padding: 8px 16px; border-left: 4px solid var(--accent); background: #fbf4f5; }
              code { background: #eef1f5; padding: 1px 5px; border-radius: 4px; }
              footer { margin-top: 32px; color: var(--muted); font-size: .85em; }
              @media (max-width: 640px) { .page { margin: 0; padding: 20px 16px; border-radius: 0; } }
              @media print { body { background: #fff; } .page { box-shadow: none; margin: 0; max-width: none; } }
            </style>
            </head>
            <body>
            <div class="page">
            <header>
              <h1>Language feedback for {{name}}</h1>
              <p>Toastmasters Language Evaluation · {{date:yyyy-MM-dd}}</p>
            </header>
            {{body}}
            <footer>Generated with the help of AI from a speech-to-text transcript – recognition errors are possible.</footer>
            </div>
            </body>
            </html>
            """;
    }
}
