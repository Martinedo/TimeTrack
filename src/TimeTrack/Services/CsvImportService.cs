using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TimeTrack.Services;

/// <summary>
/// Imports a Toggl Track CSV export into the local DB.
/// Only the fields we support (client, project, description, ticket, tags, start/end) are used;
/// unsupported columns (User, Email, Task, Billable) are ignored.
/// Missing clients/projects are created on the fly.
/// If a description begins with a bare numeric token ("6695 ..."), that token is used as the ticket number.
/// </summary>
public class CsvImportService
{
    private static readonly string[] DefaultProjectColors =
    {
        "#4A9EFF", "#E03D3D", "#3DB371", "#E0A93D",
        "#8E5BD8", "#3DCDD8", "#D83D8E", "#7A7A7A",
    };

    public class Result
    {
        public int Imported;
        public int Skipped;
        public int ClientsCreated;
        public int ProjectsCreated;
        public List<string> Errors { get; } = new();
    }

    public Result Import(string path)
    {
        var res = new Result();
        if (!File.Exists(path))
        {
            res.Errors.Add("File not found: " + path);
            return res;
        }

        using var stream = File.OpenRead(path);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var rows = ParseCsv(reader);
        if (rows.Count == 0)
        {
            res.Errors.Add("Empty CSV.");
            return res;
        }

        var header = rows[0];
        var idx = BuildHeaderIndex(header);

        int? iClient = idx.TryGetValue("client", out var a) ? a : null;
        int? iProject = idx.TryGetValue("project", out var b) ? b : null;
        int? iDesc = idx.TryGetValue("description", out var c) ? c : null;
        int? iStartDate = idx.TryGetValue("start date", out var d) ? d : null;
        int? iStartTime = idx.TryGetValue("start time", out var e2) ? e2 : null;
        int? iEndDate = idx.TryGetValue("end date", out var f) ? f : null;
        int? iEndTime = idx.TryGetValue("end time", out var g) ? g : null;
        int? iTags = idx.TryGetValue("tags", out var h) ? h : null;

        if (iProject == null || iStartDate == null || iStartTime == null || iEndDate == null || iEndTime == null)
        {
            res.Errors.Add("Missing required columns (need Project, Start date, Start time, End date, End time).");
            return res;
        }

        // Cache upserted clients/projects by name to avoid N round-trips.
        var clientCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var projectCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // key = "clientId|name"

        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            try
            {
                var clientName = SafeGet(row, iClient)?.Trim() ?? string.Empty;
                var projectName = SafeGet(row, iProject)?.Trim() ?? string.Empty;
                var description = SafeGet(row, iDesc)?.Trim() ?? string.Empty;
                var tag = NormalizeTags(SafeGet(row, iTags));
                var sd = SafeGet(row, iStartDate)?.Trim() ?? string.Empty;
                var st = SafeGet(row, iStartTime)?.Trim() ?? string.Empty;
                var ed = SafeGet(row, iEndDate)?.Trim() ?? string.Empty;
                var et = SafeGet(row, iEndTime)?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(projectName))
                {
                    res.Skipped++;
                    res.Errors.Add($"Row {r + 1}: missing project.");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(clientName)) clientName = "(no client)";

                if (!TryParseLocal(sd, st, out var startLocal) ||
                    !TryParseLocal(ed, et, out var endLocal))
                {
                    res.Skipped++;
                    res.Errors.Add($"Row {r + 1}: unparseable start/end.");
                    continue;
                }

                if (endLocal < startLocal)
                {
                    res.Skipped++;
                    res.Errors.Add($"Row {r + 1}: end before start.");
                    continue;
                }

                // Upsert client
                if (!clientCache.TryGetValue(clientName, out var clientId))
                {
                    var existing = EntryRepository.FindClientByName(clientName);
                    if (existing != null)
                    {
                        clientId = existing.Id;
                    }
                    else
                    {
                        clientId = EntryRepository.AddClient(clientName);
                        res.ClientsCreated++;
                    }
                    clientCache[clientName] = clientId;
                }

                // Upsert project
                var projKey = clientId + "|" + projectName;
                if (!projectCache.TryGetValue(projKey, out var projectId))
                {
                    var existing = EntryRepository.FindProjectByNameAndClient(projectName, clientId);
                    if (existing != null)
                    {
                        projectId = existing.Id;
                    }
                    else
                    {
                        var color = DefaultProjectColors[Math.Abs(projectName.GetHashCode()) % DefaultProjectColors.Length];
                        projectId = EntryRepository.AddProject(projectName, color, clientId);
                        res.ProjectsCreated++;
                    }
                    projectCache[projKey] = projectId;
                }

                // Split "1234 rest..." into ticket + description.
                var (ticket, descNoTicket) = ExtractTicket(description);

                var startUtc = DateTime.SpecifyKind(startLocal, DateTimeKind.Local).ToUniversalTime();
                var endUtc = DateTime.SpecifyKind(endLocal, DateTimeKind.Local).ToUniversalTime();

                EntryRepository.AddEntry(ticket, descNoTicket, projectId, startUtc, endUtc, tag);
                res.Imported++;
            }
            catch (Exception ex)
            {
                res.Skipped++;
                res.Errors.Add($"Row {r + 1}: {ex.Message}");
            }
        }

        return res;
    }

    // Either a known JIRA key (I3B-1547, I3MIO-123, MAC-123) or a plain number, followed by whitespace/end.
    private static readonly Regex TicketRegex = new(
        @"^\s*((?:I3B|I3MIO|MAC)-\d+|\d+)(?:\s+(.*))?$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    /// <summary>Trims each comma-separated tag and drops empties: " a ,b,, " becomes "a, b".</summary>
    internal static string NormalizeTags(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return string.Join(", ", raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    internal static (string ticket, string description) ExtractTicket(string description)
    {
        if (string.IsNullOrEmpty(description)) return (string.Empty, string.Empty);
        var m = TicketRegex.Match(description);
        if (m.Success) return (m.Groups[1].Value.ToUpperInvariant(), m.Groups[2].Value.Trim());
        return (string.Empty, description);
    }

    private static bool TryParseLocal(string date, string time, out DateTime localDt)
    {
        localDt = default;
        if (string.IsNullOrWhiteSpace(date) || string.IsNullOrWhiteSpace(time)) return false;
        var combined = date + " " + time;
        var formats = new[]
        {
            "yyyy-MM-dd HH:mm:ss",
            "yyyy-MM-dd H:mm:ss",
            "yyyy-MM-dd HH:mm",
            "yyyy/MM/dd HH:mm:ss",
            "MM/dd/yyyy HH:mm:ss",
        };
        if (DateTime.TryParseExact(combined, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal, out localDt))
            return true;
        return DateTime.TryParse(combined, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out localDt);
    }

    private static string? SafeGet(List<string> row, int? i)
        => (i is int idx && idx >= 0 && idx < row.Count) ? row[idx] : null;

    private static Dictionary<string, int> BuildHeaderIndex(List<string> header)
    {
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < header.Count; i++)
        {
            var key = (header[i] ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(key) && !dict.ContainsKey(key))
                dict[key] = i;
        }
        return dict;
    }

    // --- Minimal RFC 4180-ish CSV parser: handles quoted fields, "" escape, CR/LF, commas. ---

    internal static List<List<string>> ParseCsv(TextReader reader)
    {
        var rows = new List<List<string>>();
        var field = new StringBuilder();
        var row = new List<string>();
        bool inQuotes = false;
        int c;
        while ((c = reader.Read()) != -1)
        {
            var ch = (char)c;
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (reader.Peek() == '"') { field.Append('"'); reader.Read(); }
                    else inQuotes = false;
                }
                else field.Append(ch);
            }
            else
            {
                if (ch == '"') inQuotes = true;
                else if (ch == ',') { row.Add(field.ToString()); field.Clear(); }
                else if (ch == '\r')
                {
                    if (reader.Peek() == '\n') reader.Read();
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row); row = new List<string>();
                }
                else if (ch == '\n')
                {
                    row.Add(field.ToString()); field.Clear();
                    rows.Add(row); row = new List<string>();
                }
                else field.Append(ch);
            }
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString()); rows.Add(row); }
        // Trim trailing empty rows
        while (rows.Count > 0 && rows[rows.Count - 1].Count == 1 && string.IsNullOrEmpty(rows[rows.Count - 1][0]))
            rows.RemoveAt(rows.Count - 1);
        return rows;
    }
}
