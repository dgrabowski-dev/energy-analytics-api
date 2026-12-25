namespace Energy.Data.Import;

/// <summary>A building from BDG2's metadata.csv.</summary>
public sealed record Bdg2Building(string BuildingId, string SiteId, string PrimaryUse, double? FloorAreaM2, string TimeZone);

/// <summary>
/// Reads the Building Data Genome Project 2 files (https://github.com/buds-lab/building-data-genome-project-2,
/// CC BY-SA 4.0). The files are read line by line, because electricity_cleaned.csv is about 175 MB.
/// </summary>
public static class Bdg2Reader
{
    public static List<Bdg2Building> ReadMetadata(TextReader reader, string siteId)
    {
        var header = Columns(reader);
        var buildings = new List<Bdg2Building>();

        while (reader.ReadLine() is { } line)
        {
            var fields = Csv.Split(line);
            if (fields[header["site_id"]] != siteId || fields[header["electricity"]] != "Yes")
            {
                continue;
            }

            buildings.Add(new Bdg2Building(
                fields[header["building_id"]],
                siteId,
                fields[header["primaryspaceusage"]] is { Length: > 0 } use ? use : "Unknown",
                Csv.Number(fields[header["sqm"]]),
                fields[header["timezone"]]));
        }

        return buildings;
    }

    /// <summary>Air temperatures for one BDG2 site, in the file's local time.</summary>
    public static IEnumerable<(DateTime Local, double TemperatureC)> ReadWeather(TextReader reader, string siteId)
    {
        var header = Columns(reader);
        while (reader.ReadLine() is { } line)
        {
            var fields = Csv.Split(line);
            if (fields[header["site_id"]] == siteId && Csv.Number(fields[header["airTemperature"]]) is { } temperature)
            {
                yield return (Csv.Timestamp(fields[header["timestamp"]]), temperature);
            }
        }
    }

    /// <summary>
    /// Rows of the wide meter file (one column per building), keeping only <paramref name="buildingIds"/>.
    /// Blank and negative values are left out.
    /// </summary>
    public static IEnumerable<(DateTime Local, IReadOnlyList<(string BuildingId, double Kwh)> Values)> ReadElectricity(TextReader reader, IReadOnlyCollection<string> buildingIds)
    {
        var header = Columns(reader);
        var wanted = buildingIds.Where(header.ContainsKey).Select(id => (Id: id, Column: header[id])).ToList();

        while (reader.ReadLine() is { } line)
        {
            var fields = line.Split(','); // numbers only, no quoting
            var values = new List<(string, double)>(wanted.Count);
            foreach (var (id, column) in wanted)
            {
                if (Csv.Number(fields[column]) is { } kwh && kwh >= 0)
                {
                    values.Add((id, kwh));
                }
            }

            yield return (Csv.Timestamp(fields[0]), values);
        }
    }

    private static Dictionary<string, int> Columns(TextReader reader)
    {
        var line = reader.ReadLine() ?? throw new InvalidDataException("The file is empty.");
        return Csv.Split(line).Select((name, index) => (name, index)).ToDictionary(c => c.name, c => c.index);
    }
}
