using Energy.Data.Import;

namespace Energy.Data.Tests;

/// <summary>Small extracts in the real BDG2 layouts (header names and order as in the published files).</summary>
public sealed class Bdg2ReaderTests
{
    private const string Metadata = """
        building_id,site_id,building_id_kaggle,site_id_kaggle,primaryspaceusage,sub_primaryspaceusage,sqm,sqft,lat,lng,timezone,electricity,hotwater
        Panther_office_Hannah,Panther,,0.0,Office,"Office, Admin",1200.5,12922.0,28.51,-81.37,US/Eastern,Yes,
        Panther_parking_Asia,Panther,,0.0,Parking,Parking Garage,,,28.51,-81.37,US/Eastern,,
        Fox_education_Ollie,Fox,,2.0,Education,School,800.0,8611.0,33.4,-111.9,US/Mountain,Yes,
        Panther_lodging_Cora,Panther,,0.0,,Residence Hall,500.0,5382.0,28.51,-81.37,US/Eastern,Yes,
        """;

    [Fact]
    public void Metadata_keeps_only_the_site_and_buildings_with_electricity()
    {
        var buildings = Bdg2Reader.ReadMetadata(new StringReader(Metadata), "Panther");

        Assert.Equal(["Panther_office_Hannah", "Panther_lodging_Cora"], buildings.Select(b => b.BuildingId));
        Assert.Equal(new Bdg2Building("Panther_office_Hannah", "Panther", "Office", 1200.5, "US/Eastern"), buildings[0]);
        Assert.Equal("Unknown", buildings[1].PrimaryUse);
    }

    [Fact]
    public void Quoted_fields_with_commas_do_not_shift_columns()
    {
        var building = Bdg2Reader.ReadMetadata(new StringReader(Metadata), "Panther")[0];

        Assert.Equal("US/Eastern", building.TimeZone);
    }

    [Fact]
    public void Electricity_keeps_requested_columns_and_skips_blanks_and_negatives()
    {
        const string electricity = """
            timestamp,Panther_parking_Lorriane,Panther_office_Hannah,Panther_lodging_Cora
            2016-01-01 00:00:00,1.0,12.5,
            2016-01-01 01:00:00,1.0,-3.0,4.25
            """;

        var rows = Bdg2Reader.ReadElectricity(new StringReader(electricity), ["Panther_office_Hannah", "Panther_lodging_Cora", "Missing_building"]).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal(new DateTime(2016, 1, 1, 0, 0, 0), rows[0].Local);
        Assert.Equal([("Panther_office_Hannah", 12.5)], rows[0].Values);
        Assert.Equal([("Panther_lodging_Cora", 4.25)], rows[1].Values);
    }

    [Fact]
    public void Weather_keeps_the_site_and_skips_missing_temperatures()
    {
        const string weather = """
            timestamp,site_id,airTemperature,cloudCoverage,dewTemperature,precipDepth1HR,precipDepth6HR,seaLvlPressure,windDirection,windSpeed
            2016-01-01 00:00:00,Panther,19.4,,19.4,0.0,,,0.0,0.0
            2016-01-01 01:00:00,Panther,,6.0,21.1,-1.0,,1019.4,0.0,0.0
            2016-01-01 00:00:00,Fox,5.0,,1.0,0.0,,,0.0,0.0
            """;

        var observations = Bdg2Reader.ReadWeather(new StringReader(weather), "Panther").ToList();

        Assert.Equal([(new DateTime(2016, 1, 1, 0, 0, 0), 19.4)], observations);
    }
}
