# Energy analytics API

[![CI](https://github.com/dgrabowski-dev/energy-analytics-api/actions/workflows/ci.yml/badge.svg)](https://github.com/dgrabowski-dev/energy-analytics-api/actions/workflows/ci.yml)

I built this ASP.NET Core API and dashboard to answer the questions an energy manager asks about a portfolio of buildings:

- **Where is energy wasted when buildings are closed?** Every site ranked by out-of-hours use above its always-on baseload, with an estimated cost.
- **What does each site use, and when?** Daily use, baseload, peak, the open/closed split and the average daily load profile.
- **Did a change actually save energy, or was it just a mild winter?** A weather-normalised comparison of two periods (a degree-day regression, IPMVP Option C style), with fit statistics that say whether to trust it.

![Portfolio ranking of out-of-hours waste](docs/images/portfolio.png)

It runs on a reproducible synthetic portfolio of 40 UK buildings, or on real buildings from the public [Building Data Genome Project 2](https://github.com/buds-lab/building-data-genome-project-2).

I also used it for performance work: I measured the portfolio report, removed an N+1 query pattern, and added a columnstore index and caching. Tests check that the faster version gives the same answers as the naive one.

<details>
<summary>Site page: daily use and the load profile, where the after-closing shoulder from 16:00 to 20:00 is the planted waste</summary>

![Site detail with daily use and hourly profile](docs/images/site.png)

</details>

## How it fits together

```mermaid
flowchart LR
    subgraph Import["tools/Energy.Import"]
        SYN[Synthetic portfolio<br/>seeded, planted behaviours]
        BDG[BDG2 CSV reader<br/>local time → UTC]
    end
    SYN & BDG -->|SqlBulkCopy| DB[(SQL Server<br/>Readings: clustered meter+time<br/>+ columnstore)]
    DB -->|hourly site totals<br/>one grouped query, streamed| RS[IReadingSource]
    RS --> AN[Energy.Analytics<br/>baseload · out-of-hours<br/>degree days · regression]
    AN --> REP[UsageReports]
    REP --> C[HybridCache]
    C --> API[Minimal API<br/>/api/...]
    C --> UI[Blazor SSR dashboard<br/>SVG charts]
```

| Project | What it holds |
|---|---|
| `src/Energy.Analytics` | The analysis: no dependencies, every figure unit-tested against hand-worked answers |
| `src/Energy.Data` | EF Core model and migrations, importers, the two reading sources, reports and caching |
| `src/Energy.Web` | Minimal API with OpenAPI, health check, and a server-rendered Blazor dashboard |
| `tools/Energy.Import` | CLI that loads the synthetic portfolio or a BDG2 site |
| `tools/Energy.LoadTest` | Small closed-loop load generator used to measure the performance work |
| `tests/*` | Unit tests, plus integration tests against real SQL Server |

## API

| Endpoint | Returns |
|---|---|
| `GET /api/sites` | Sites with use type, floor area, time zone and opening hours |
| `GET /api/portfolio/out-of-hours?from=2025-01-01&to=2026-01-01` | Every site ranked by excess out-of-hours kWh, with share, baseload, kWh/m² and cost |
| `GET /api/sites/{id}/usage?from=…&to=…` | Daily figures, period summary and load profile for one site |
| `GET /api/sites/{id}/weather-normalised?baselineFrom=…&baselineTo=…&reportingFrom=…&reportingTo=…` | Model coefficients, R², CV(RMSE), actual vs expected, monthly breakdown |
| `GET /openapi/v1.json`, `GET /health` | OpenAPI document, health check (includes the database) |

`to` is exclusive and dates are local to each site. Periods can be up to 731 days. Errors are RFC 9457 problem details: 400 for an invalid period, 404 for an unknown site, and 422 when there is too little data to build a weather model.

```bash
curl "http://localhost:5290/api/sites/3/weather-normalised?baselineFrom=2024-01-01&baselineTo=2025-01-01&reportingFrom=2025-01-01&reportingTo=2026-01-01"
```

```json
{
  "site": { "code": "SYN-003", "name": "Station Road Shopping Arcade", "...": "..." },
  "kwhPerHeatingDegreeDay": 11.6,
  "extraKwhPerOpenDay": 346,
  "rSquared": 0.991,
  "cvRmse": 0.024,
  "modelIsReliable": true,
  "actualKwh": 173118,
  "expectedKwh": 181124,
  "differencePercent": -0.044,
  "months": [ { "year": 2025, "month": 1, "actualKwh": 17878, "expectedKwh": 17652 }, "..." ]
}
```

I planted a 15% cut in that site's open-hours load from June 2025. The model finds a 4.4% saving for the year, even though 2025's weather differed from 2024's.

## Run it

You need the .NET 10 SDK and a SQL Server: LocalDB on Windows, or Docker.

**Windows with LocalDB** (the Development settings already point at it):

```bash
dotnet run --project tools/Energy.Import -- synthetic --connection "Server=(localdb)\MSSQLLocalDB;Database=Energy;Integrated Security=True;TrustServerCertificate=True"
dotnet run --project src/Energy.Web          # http://localhost:5290
```

**Docker** (SQL Server and the web app):

```bash
cp .env.example .env                         # set MSSQL_SA_PASSWORD
docker compose up -d --build
export ConnectionStrings__Energy="Server=localhost,1433;Database=Energy;User Id=sa;Password=<your password>;TrustServerCertificate=True"
dotnet run --project tools/Energy.Import -- synthetic
# http://localhost:8080
```

The import generates and loads about 1.4 million readings in roughly 10 seconds.

To use real buildings instead, download `metadata/metadata.csv`, `weather/weather.csv` and `meters/cleaned/electricity_cleaned.csv` from [BDG2](https://github.com/buds-lab/building-data-genome-project-2) (they're in Git LFS, so use the Download button), keep that folder layout under `data/bdg2/` (git-ignored), and run:

```bash
dotnet run --project tools/Energy.Import -- bdg2 --data data/bdg2 --site Panther
```

BDG2 is licensed CC BY-SA 4.0. Its buildings come without opening hours, so they get Mon–Fri 08:00–18:00.

## Tests

| Suite | What it proves | Needs |
|---|---|---|
| `Energy.Analytics.Tests` | Percentiles, baseload, the out-of-hours split, half-hourly data, degree days, regression recovering exact coefficients, weather normalisation finding a 10% saving in a colder year | nothing |
| `Energy.Data.Tests` | BDG2 parsing (quoted commas, blanks, negatives), DST conversion (missing spring hour, repeated autumn hour), synthetic data reproducibility | nothing |
| `Energy.IntegrationTests` | Import completeness, **parity between the naive and the optimised query paths**, **query counts that do not grow with the number of sites**, known answers (the planted waste and retrofits are found and nothing else is), the API's status codes, the dashboard rendering | Docker, or `ENERGY_TEST_SQLSERVER` set to a connection string |

```bash
dotnet test
# Without Docker, against LocalDB:
ENERGY_TEST_SQLSERVER="Server=(localdb)\MSSQLLocalDB;Integrated Security=True;TrustServerCertificate=True" dotnet test
```

## Known limitations

Where my design stops:

- **Excess out-of-hours includes weather-driven overnight heating**, so sites with no planted waste still show 3–6%. It is a "look here first" ranking, not a verified waste figure.
- **No holiday calendars.** School holidays count as open days.
- **Linear degree-day model with fixed base temperatures.** Change-point models fit real heating better; expect lower R² on BDG2 buildings than on synthetic ones.
- **Electricity only, hourly only in the importers.** The analysis library supports any interval length (it is tested with half-hourly data).
- **Up to 10 minutes of staleness after an import**, by design: readings only change on import, so a short cache expiry is enough.
- **No authentication.** I kept this to the analysis and data access; in production it would sit behind the organisation's identity provider.
- **Single SQL Server table.** It is fine at tens of millions of rows; national-scale data would need partitioning or a time-series store.

## Licence

Code: MIT. BDG2 data, if you import it, is CC BY-SA 4.0 and is not part of this repository.
