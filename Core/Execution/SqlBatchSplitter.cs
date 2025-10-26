using System.Text.RegularExpressions;

namespace Sqlmig.Core.Execution;

/// <summary>
/// Splits SQL scripts into batches based on GO statements.
/// </summary>
public static class SqlBatchSplitter
{
    private static readonly Regex GoRegex = new(@"^\s*GO\s*(\d+)?\s*$", 
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled);

    /// <summary>
    /// Splits a SQL script into batches separated by GO statements.
    /// </summary>
    /// <param name="script">The full SQL script content</param>
    /// <returns>Collection of SQL batches</returns>
    public static IEnumerable<string> Split(string script)
    {
        if (string.IsNullOrWhiteSpace(script))
        {
            yield break;
        }

        var lines = script.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        var currentBatch = new List<string>();
        bool inMultiLineComment = false;
        bool inString = false;

        foreach (var line in lines)
        {
            var trimmedLine = line.Trim();

            // T            // Track multi-line comments (handle multiple comment blocks per line)
            if (!inString)
            {
                int idx = 0;
                while (idx < line.Length)
                {
                    if (!inMultiLineComment)
                    {
                        int startComment = line.IndexOf("/*", idx, StringComparison.Ordinal);
                        int startString = line.IndexOf("'", idx);
                        // If next token is a string, skip comment detection inside string
                        if (startString >= 0 && (startComment < 0 || startString < startComment))
                        {
                            // Enter string, skip to next quote
                            int endString = line.IndexOf("'", startString + 1);
                            if (endString < 0)
                                break;
                            idx = endString + 1;
                            continue;
                        }
                        if (startComment >= 0)
                        {
                            inMultiLineComment = true;
                            idx = startComment + 2;
                            continue;
                        }
                        break;
                    }
                    else
                    {
                        int endComment = line.IndexOf("*/", idx, StringComparison.Ordinal);
                        if (endComment >= 0)
                        {
                            inMultiLineComment = false;
                            idx = endComment + 2;
                            continue;
                        }
                        // If no end of comment, rest of line is inside comment
                        break;
                    }
                }
            }

            // Skip GO detection if we're in a comment or string
            if (!inMultiLineComment && !inString)
            {
                // Check if this line is a GO statement
                if (GoRegex.IsMatch(trimmedLine))
                {
                    // Extract repeat count if present (e.g., GO 5)
                    var match = GoRegex.Match(trimmedLine);
                    var repeatCount = 1;
                    if (match.Groups.Count > 1 && int.TryParse(match.Groups[1].Value, out var count))
                    {
                        repeatCount = count;
                    }

                    if (currentBatch.Count > 0)
                    {
                        var batch = string.Join(Environment.NewLine, currentBatch);
                        
                        // Yield the batch multiple times if repeat count > 1
                        for (int i = 0; i < repeatCount; i++)
                        {
                            yield return batch;
                        }
                        
                        currentBatch.Clear();
                    }
                    continue;
                }
            }

            // T // Track string literals, handling escaped single quotes (e.g., 'It''s')
            int index = 0;
            while (index < line.Length)
            {
                if (line[index] == '\'')
                {
                    // Check for escaped quote
                    if (index + 1 < line.Length && line[index + 1] == '\'')
                    {
                        // Skip the escaped quote
                        index += 2;
                        continue;
                    }
                    // Toggle inString for unescaped quote
                    inString = !inString;
                }
                index++;
            }

            currentBatch.Add(line);
        }

        // Yield any remaining batch
        if (currentBatch.Count > 0)
        {
            yield return string.Join(Environment.NewLine, currentBatch);
        }
    }
}

