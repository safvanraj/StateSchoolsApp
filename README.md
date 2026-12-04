# US Public Schools & Universities by State 🏫🎓

An ASP.NET Core web app that shows how many **public schools, school districts, students and public colleges** each US state has. Pick a state from the dropdown, or see the totals for the whole country.

The numbers come **live from official U.S. Department of Education data**, so the app picks up each new year's release automatically. A local data file keeps it working even when the data service is down.

![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![ASP.NET Core](https://img.shields.io/badge/ASP.NET%20Core-Web%20API-512BD4)
![No API keys](https://img.shields.io/badge/API%20keys-none%20needed-brightgreen)

## Features

- **All 50 states plus Washington, DC**, and a whole-USA summary
- **K-12**: public schools, school districts and student enrollment
- **Higher education**: public 4-year universities, public 2-year community colleges, and all degree-granting colleges (public and private)
- **Live data** from the [Urban Institute Education Data API](https://educationdata.urban.org/), which serves the official NCES datasets
- **Always the newest year**: the app finds the latest published year by itself
- **Fast**: data is cached in memory for 24 hours, so clicks are instant
- **Reliable**: if the API is unavailable, the app uses the backup file `Data/education-data.json` and tries the API again an hour later
- **Clear sourcing**: the page shows whether the numbers are live or from the backup, and which school year they cover

## Tech stack

| Layer    | Technology |
|----------|------------|
| Backend  | ASP.NET Core 10, Web API controllers, a singleton data service with an in-memory cache |
| Frontend | Plain HTML, CSS and JavaScript (`fetch`) |
| Data     | Urban Institute Education Data API (NCES Common Core of Data and IPEDS), plus a JSON backup |

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Run it

```bash
git clone https://github.com/safvanraj/StateSchoolsApp.git
cd StateSchoolsApp
dotnet run
```

Open the `http://localhost:xxxx` address printed in the terminal. The first page load takes a few seconds while live data is fetched; after that it's instant.

## API endpoints

| Method | Route                  | Returns |
|--------|------------------------|---------|
| GET    | `/api/states`          | List of state names, sorted A to Z |
| GET    | `/api/states/{name}`   | Numbers for one state (not case-sensitive), e.g. `/api/states/texas`. Returns 404 for an unknown name. |
| GET    | `/api/states/summary`  | Totals for the whole USA |
| GET    | `/api/states/info`     | Where the data came from (`live` or `file`) and the school years it covers |

Example response from `/api/states/Alabama`:

```json
{
  "state": "Alabama",
  "publicSchools": 1541,
  "schoolDistricts": 162,
  "students": 751060,
  "allColleges": 59,
  "publicColleges": 37,
  "public4Year": 14,
  "public2Year": 23
}
```

## Project structure

```
StateSchoolsApp/
├── Program.cs                        # App setup: controllers, data service, static files
├── StateSchoolsApp.csproj            # Project file (.NET 10)
├── Controllers/
│   └── StatesController.cs           # The /api/states endpoints
├── Services/
│   └── EducationDataService.cs       # Fetches live data, caches it, falls back to the JSON file
├── Models/
│   └── StateEducation.cs             # One state's numbers
├── Data/
│   └── education-data.json           # Backup data (NCES, 2024-25 schools and 2022-23 colleges)
└── wwwroot/
    └── index.html                    # The web page
```

## How it works

```
Browser ──► /api/states/Texas ──► StatesController ──► EducationDataService
                                                         │
                                       fresh in cache? ──┤── yes ─► return it
                                                         │
                                                         ├── no ──► Education Data API (NCES)
                                                         │            │ success → cache for 24 h
                                                         │            │ failure → backup JSON file
                                                         ▼
                                                   numbers for Texas
```

The data service makes four small "summary" requests, one after another, because the API times out if it gets several at once:

| Number shown | Dataset | How it is counted |
|---|---|---|
| Public schools | NCES Common Core of Data, school directory | Schools per state |
| Students | NCES Common Core of Data, school directory | Sum of enrollment |
| School districts | NCES Common Core of Data, district directory | Districts per state |
| Colleges | IPEDS directory (degree-granting only) | Grouped by sector: 1 = public 4-year, 4 = public 2-year, 1 to 6 = all 2-year and 4-year colleges |

For each dataset the app tries this year first, then each earlier year, until it finds published data.

## Notes on the data

- Government education statistics are published **once a year**, so "live" means the app picks up each new annual release automatically, not that numbers change daily.
- IPEDS groups colleges by the highest degree they award. A community college that now offers a bachelor's degree counts as 4-year, so the split between 4-year and 2-year can differ a little from older published tables.

## Data sources

- U.S. Department of Education, National Center for Education Statistics (NCES): Common Core of Data (CCD) and the Integrated Postsecondary Education Data System (IPEDS)
- Accessed through the [Urban Institute Education Data Portal](https://educationdata.urban.org/)

## Deploy (free)

[![Deploy to Render](https://render.com/images/deploy-to-render-button.svg)](https://render.com/deploy?repo=https://github.com/safvanraj/StateSchoolsApp)

The repo includes a `Dockerfile` and a `render.yaml`, so it runs on [Render](https://render.com)'s free plan:

1. Sign in to Render with GitHub.
2. Click **New → Blueprint** and pick this repo (or use the button above).
3. Click **Deploy**. Every `git push` redeploys the app automatically.

On the free plan the app sleeps after 15 minutes with no visitors, and the first visit after that takes about a minute to wake it.

To run it with Docker anywhere else:

```bash
docker build -t stateschoolsapp .
docker run -p 8080:8080 stateschoolsapp
```

## Author

**Mohmedsafvan Raj** · [@safvanraj](https://github.com/safvanraj)
