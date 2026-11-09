using System.Text.RegularExpressions;

namespace emMDee.Services;

/// <summary>
/// Ticks and unticks GFM task-list items (<c>- [ ] item</c> / <c>- [x] item</c>) in the
/// markdown file they were rendered from.
///
/// A task checkbox has no id, so the page identifies one by its position: "the Nth task of
/// T, currently unticked". This class finds the task markers in the source independently and
/// writes only when that independent count agrees with the page's, and the Nth marker is in
/// the state the page saw. Anything else — a marker the scan sees that the renderer did not
/// (inside an HTML block or an indented code block), a file edited since it was rendered — is
/// REFUSED and the file is left alone. Only the one character between the brackets changes.
/// </summary>
public static class TaskListService
{
    // A list item whose text starts with "[ ] ", "[x] " or "[X] ", optionally inside
    // blockquotes. marked requires a space after the closing bracket, so this does too.
    private static readonly Regex TaskLine = new(
        @"^((?:[ \t]*>[ \t]?)*[ \t]*(?:[-*+]|\d{1,9}[.)])[ \t]+)\[([ xX])\] ",
        RegexOptions.Compiled);

    // An opening or closing code fence, optionally inside blockquotes and list indentation.
    private static readonly Regex Fence = new(
        @"^(?:[ \t]*>[ \t]?)*[ \t]*(`{3,}|~{3,})",
        RegexOptions.Compiled);

    /// <summary>One task marker found in the source.</summary>
    /// <param name="StateIndex">Offset of the character between the brackets.</param>
    public readonly record struct TaskMarker(int StateIndex, bool Checked);

    /// <summary>Every task-list marker outside fenced code, in document order.</summary>
    public static List<TaskMarker> FindMarkers(string markdown)
    {
        var markers = new List<TaskMarker>();
        if (string.IsNullOrEmpty(markdown))
            return markers;

        char fenceChar = '\0';
        int fenceLength = 0;
        int lineStart = 0;

        while (lineStart <= markdown.Length)
        {
            var newline = markdown.IndexOf('\n', lineStart);
            var lineEnd = newline < 0 ? markdown.Length : newline;
            var line = markdown[lineStart..lineEnd];

            var fence = Fence.Match(line);
            if (fenceChar != '\0')
            {
                // Inside a fence: only a run of the same character, at least as long, closes it.
                if (fence.Success && fence.Groups[1].Value[0] == fenceChar
                    && fence.Groups[1].Length >= fenceLength
                    && line[(fence.Index + fence.Length)..].Trim().Length == 0)
                {
                    fenceChar = '\0';
                }
            }
            else if (fence.Success)
            {
                fenceChar = fence.Groups[1].Value[0];
                fenceLength = fence.Groups[1].Length;
            }
            else
            {
                var task = TaskLine.Match(line);
                if (task.Success)
                {
                    var state = task.Groups[2];
                    markers.Add(new TaskMarker(lineStart + state.Index, state.Value != " "));
                }
            }

            if (newline < 0)
                break;
            lineStart = newline + 1;
        }

        return markers;
    }

    /// <summary>
    /// Returns <paramref name="markdown"/> with task <paramref name="index"/> (zero-based, in
    /// document order) set to <paramref name="check"/>, or a refusal.
    /// </summary>
    /// <param name="total">How many task checkboxes the page rendered.</param>
    /// <param name="wasChecked">The state the page showed before the click.</param>
    public static AnswerFieldService.ApplyResult Toggle(
        string markdown, int index, int total, bool wasChecked, bool check)
    {
        var markers = FindMarkers(markdown);

        if (markers.Count != total)
            return AnswerFieldService.ApplyResult.Refused(
                $"page rendered {total} tasks but the source has {markers.Count}; refusing to guess");
        if (index < 0 || index >= markers.Count)
            return AnswerFieldService.ApplyResult.Refused($"task {index} is out of range");

        var marker = markers[index];
        if (marker.Checked != wasChecked)
            return AnswerFieldService.ApplyResult.Refused(
                $"task {index} changed on disk since it was rendered");

        if (marker.Checked == check)
            return AnswerFieldService.ApplyResult.Ok(markdown);

        // A fresh tick is always a lowercase x, the GFM spelling.
        var replacement = check ? 'x' : ' ';
        return AnswerFieldService.ApplyResult.Ok(
            markdown[..marker.StateIndex] + replacement + markdown[(marker.StateIndex + 1)..]);
    }
}
