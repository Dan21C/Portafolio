using System.Text;

namespace APX.Application.Leads.Import;

/// <summary>
/// Lector CSV (RFC 4180) sin dependencias: comillas dobles, saltos de línea dentro de comillas y "" como comilla escapada.
/// Detecta el separador (coma, punto y coma o tabulación) en la fila de encabezados, quita el BOM y, si el archivo no es
/// UTF-8 válido (p. ej. guardado desde Excel en Windows), lo lee como Windows-1252/Latin-1.
/// </summary>
public sealed class CsvTable
{
    public required IReadOnlyList<string> Headers { get; init; }
    /// <summary>Filas de datos (sin encabezados ni filas vacías). Cada fila tiene tantas celdas como encabezados.</summary>
    public required IReadOnlyList<CsvRow> Rows { get; init; }
    public required char Delimiter { get; init; }

    public static CsvTable Parse(byte[] content)
    {
        var text = Decode(content);
        var delimiter = DetectDelimiter(text);
        var records = ReadRecords(text, delimiter);
        if (records.Count == 0) throw new CsvFormatException("El archivo está vacío.");
        var headers = records[0].Select(x => x.Trim()).ToList();
        if (headers.All(string.IsNullOrEmpty)) throw new CsvFormatException("La primera fila debe tener los nombres de las columnas.");
        var duplicated = headers.Where(x => x.Length > 0).GroupBy(x => x, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (duplicated is not null) throw new CsvFormatException($"La columna \"{duplicated.Key}\" está repetida.");

        var rows = new List<CsvRow>();
        for (var i = 1; i < records.Count; i++)
        {
            var cells = records[i];
            if (cells.All(string.IsNullOrWhiteSpace)) continue;
            var normalized = new string[headers.Count];
            for (var c = 0; c < headers.Count; c++) normalized[c] = c < cells.Count ? cells[c].Trim() : string.Empty;
            // Número de fila como lo ve el usuario en Excel: encabezado = 1.
            rows.Add(new CsvRow(i + 1, normalized));
        }
        return new CsvTable { Headers = headers, Rows = rows, Delimiter = delimiter };
    }

    public int IndexOf(string? header) => header is null ? -1 : Headers.ToList().FindIndex(x => string.Equals(x, header.Trim(), StringComparison.OrdinalIgnoreCase));

    private static string Decode(byte[] content)
    {
        try { return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(content).TrimStart('﻿'); }
        catch (DecoderFallbackException) { return Encoding.Latin1.GetString(content); }
    }

    private static char DetectDelimiter(string text)
    {
        // Solo la primera línea lógica (los encabezados no suelen tener comillas con saltos de línea).
        var end = text.IndexOfAny(['\r', '\n']);
        var header = end < 0 ? text : text[..end];
        char[] candidates = [',', ';', '\t'];
        return candidates.OrderByDescending(c => header.Count(x => x == c)).First();
    }

    private static List<List<string>> ReadRecords(string text, char delimiter)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else cell.Append(ch);
                continue;
            }
            if (ch == '"' && cell.Length == 0) { quoted = true; continue; }
            if (ch == delimiter) { record.Add(cell.ToString()); cell.Clear(); continue; }
            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                record.Add(cell.ToString()); cell.Clear();
                records.Add(record); record = [];
                continue;
            }
            cell.Append(ch);
        }
        if (quoted) throw new CsvFormatException("Hay una comilla sin cerrar en el archivo.");
        if (cell.Length > 0 || record.Count > 0) { record.Add(cell.ToString()); records.Add(record); }
        return records;
    }
}

public sealed record CsvRow(int Number, IReadOnlyList<string> Cells);

public sealed class CsvFormatException(string message) : Exception(message);

/// <summary>Escritura de CSV con comillas cuando hace falta (para el reporte de errores).</summary>
public static class CsvWriter
{
    public static string Write(IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string?>> rows)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(',', headers.Select(Escape)));
        foreach (var row in rows) builder.AppendLine(string.Join(',', row.Select(Escape)));
        return builder.ToString();
    }

    private static string Escape(string? value)
    {
        value ??= string.Empty;
        // Evita inyección de fórmulas al abrir el reporte en Excel.
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@') value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
