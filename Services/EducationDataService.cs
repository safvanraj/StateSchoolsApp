using System.Text.Json;
using StateSchoolsApp.Models;

namespace StateSchoolsApp.Services;

// Gets the education numbers for every state.
//
// 1. First it asks the free Urban Institute Education Data API
//    (it serves the official U.S. Dept. of Education / NCES data).
// 2. It keeps the answer in memory for 24 hours, so we don't call the API on every click.
// 3. If the API is down, it uses our local Data/education-data.json file instead.
public class EducationDataService
{
    private const string ApiBase = "https://educationdata.urban.org/api/v1";
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(24);

    private readonly HttpClient _http;
    private readonly ILogger<EducationDataService> _logger;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private EducationSnapshot? _cached;
    private DateTime _refreshAtUtc = DateTime.MinValue;   // when to ask the API again

    public EducationDataService(ILogger<EducationDataService> logger)
    {
        _logger = logger;
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("StateSchoolsApp/1.0");
    }

    // Returns the data (from memory if it is still fresh).
    public async Task<EducationSnapshot> GetDataAsync()
    {
        if (_cached != null && DateTime.UtcNow < _refreshAtUtc)
            return _cached;

        await _lock.WaitAsync();   // only one request refreshes the data at a time
        try
        {
            if (_cached != null && DateTime.UtcNow < _refreshAtUtc)
                return _cached;

            try
            {
                _cached = await LoadFromApiAsync();
                _refreshAtUtc = DateTime.UtcNow + CacheTime;
                _logger.LogInformation("Loaded live data from the API ({Count} states).", _cached.States.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("API failed ({Message}). Using older data.", ex.Message);
                // Keep older live data if we have it; otherwise use the file.
                // Try the API again in 1 hour instead of 24.
                _cached ??= LoadFromFile();
                _refreshAtUtc = DateTime.UtcNow + TimeSpan.FromHours(1);
            }
            return _cached;
        }
        finally
        {
            _lock.Release();
        }
    }

    // ---------- Live data from the API ----------

    private async Task<EducationSnapshot> LoadFromApiAsync()
    {
        // Ask one at a time: the API times out (504) if we send several requests at once.
        var (schoolYear, schools)   = await GetLatestAsync("schools/ccd/directory/summaries?var=latitude&stat=count&by=fips");
        var (_, students)           = await GetLatestAsync("schools/ccd/directory/summaries?var=enrollment&stat=sum&by=fips");
        var (_, districts)          = await GetLatestAsync("school-districts/ccd/directory/summaries?var=latitude&stat=count&by=fips");
        var (collegeYear, colleges) = await GetLatestAsync("college-university/ipeds/directory/summaries?var=latitude&stat=count&by=fips,sector&degree_granting=1");

        var states = new List<StateEducation>();
        foreach (var (fips, name) in StateNames)
        {
            var row = new StateEducation { State = name };

            row.PublicSchools   = Sum(schools,   r => Fips(r) == fips, "latitude");
            row.Students        = Sum(students,  r => Fips(r) == fips, "enrollment");
            row.SchoolDistricts = Sum(districts, r => Fips(r) == fips, "latitude");

            // IPEDS "sector": 1 = public 4-year, 4 = public 2-year, 1-6 = all 2-year and 4-year colleges
            row.Public4Year    = Sum(colleges, r => Fips(r) == fips && Sector(r) == 1, "latitude");
            row.Public2Year    = Sum(colleges, r => Fips(r) == fips && Sector(r) == 4, "latitude");
            row.PublicColleges = row.Public4Year + row.Public2Year;
            row.AllColleges    = Sum(colleges, r => Fips(r) == fips && Sector(r) is >= 1 and <= 6, "latitude");

            states.Add(row);
        }

        // If the API answered with nothing useful, don't trust it.
        if (states.Sum(s => s.PublicSchools) == 0)
            throw new Exception("API returned no school data");

        return new EducationSnapshot(states, "live", SchoolYearLabel(schoolYear), SchoolYearLabel(collegeYear), DateTime.UtcNow);
    }

    // The newest year is not always published yet, so try this year, then last year, and so on.
    private async Task<(int Year, List<JsonElement> Rows)> GetLatestAsync(string query)
    {
        for (int year = DateTime.UtcNow.Year; year >= DateTime.UtcNow.Year - 6; year--)
        {
            using var response = await _http.GetAsync($"{ApiBase}/{query}&year={year}");

            // A year that is not published yet comes back as 400 "Invalid year argument": try the year before.
            if (response.StatusCode == System.Net.HttpStatusCode.BadRequest) continue;
            response.EnsureSuccessStatusCode();   // any other error = the API is having problems

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            if (doc.RootElement.ValueKind != JsonValueKind.Object) continue;

            var rows = doc.RootElement.GetProperty("results").EnumerateArray()
                          .Select(r => r.Clone()).ToList();
            if (rows.Count > 0) return (year, rows);
        }
        throw new Exception("No recent data found for " + query);
    }

    // Some rows have an empty (null) code: treat those as -1 so they never match a state.
    private static int Fips(JsonElement r) => Code(r, "fips");
    private static int Sector(JsonElement r) => Code(r, "sector");
    private static int Code(JsonElement r, string field) =>
        r.TryGetProperty(field, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : -1;

    private static int Sum(List<JsonElement> rows, Func<JsonElement, bool> match, string field) =>
        rows.Where(match)
            .Select(r => r.GetProperty(field))
            .Where(v => v.ValueKind == JsonValueKind.Number)
            .Sum(v => (int)v.GetDouble());

    // 2024 -> "2024-25"
    private static string SchoolYearLabel(int year) => $"{year}-{(year + 1) % 100:00}";

    // ---------- Backup: the local JSON file ----------

    private static EducationSnapshot LoadFromFile()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Data", "education-data.json");
        string json = File.ReadAllText(path);

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var states = JsonSerializer.Deserialize<List<StateEducation>>(json, options) ?? new();
        return new EducationSnapshot(states, "file", "2024-25", "2022-23", DateTime.UtcNow);
    }

    // The API uses FIPS codes for states (1 = Alabama, 48 = Texas, ...).
    private static readonly Dictionary<int, string> StateNames = new()
    {
        [1] = "Alabama", [2] = "Alaska", [4] = "Arizona", [5] = "Arkansas", [6] = "California",
        [8] = "Colorado", [9] = "Connecticut", [10] = "Delaware", [11] = "District of Columbia",
        [12] = "Florida", [13] = "Georgia", [15] = "Hawaii", [16] = "Idaho", [17] = "Illinois",
        [18] = "Indiana", [19] = "Iowa", [20] = "Kansas", [21] = "Kentucky", [22] = "Louisiana",
        [23] = "Maine", [24] = "Maryland", [25] = "Massachusetts", [26] = "Michigan",
        [27] = "Minnesota", [28] = "Mississippi", [29] = "Missouri", [30] = "Montana",
        [31] = "Nebraska", [32] = "Nevada", [33] = "New Hampshire", [34] = "New Jersey",
        [35] = "New Mexico", [36] = "New York", [37] = "North Carolina", [38] = "North Dakota",
        [39] = "Ohio", [40] = "Oklahoma", [41] = "Oregon", [42] = "Pennsylvania",
        [44] = "Rhode Island", [45] = "South Carolina", [46] = "South Dakota", [47] = "Tennessee",
        [48] = "Texas", [49] = "Utah", [50] = "Vermont", [51] = "Virginia", [53] = "Washington",
        [54] = "West Virginia", [55] = "Wisconsin", [56] = "Wyoming",
    };
}

// What the service hands back: the numbers + where they came from.
public record EducationSnapshot(
    List<StateEducation> States,
    string Source,          // "live" (API) or "file" (backup)
    string SchoolYear,      // year of the K-12 numbers, e.g. "2024-25"
    string CollegeYear,     // year of the college numbers
    DateTime LoadedAtUtc);
