using Microsoft.AspNetCore.Mvc;
using StateSchoolsApp.Models;
using StateSchoolsApp.Services;

namespace StateSchoolsApp.Controllers;

[ApiController]
[Route("api/states")]          // all URLs here start with /api/states
public class StatesController : ControllerBase
{
    // The service gets the data (live from the API, or from the JSON file as backup).
    private readonly EducationDataService _data;

    public StatesController(EducationDataService data)
    {
        _data = data;
    }

    // GET /api/states  -> list of state names (for the dropdown)
    [HttpGet]
    public async Task<IActionResult> GetStateNames()
    {
        var snapshot = await _data.GetDataAsync();
        var names = snapshot.States.Select(s => s.State).OrderBy(n => n).ToList();
        return Ok(names);
    }

    // GET /api/states/info  -> where the data came from and which year it is
    [HttpGet("info")]
    public async Task<IActionResult> GetInfo()
    {
        var snapshot = await _data.GetDataAsync();
        return Ok(new
        {
            source = snapshot.Source,
            schoolYear = snapshot.SchoolYear,
            collegeYear = snapshot.CollegeYear,
            loadedAtUtc = snapshot.LoadedAtUtc
        });
    }

    // GET /api/states/Texas  -> all numbers for one state
    [HttpGet("{name}")]
    public async Task<IActionResult> GetState(string name)
    {
        var snapshot = await _data.GetDataAsync();
        var state = snapshot.States.FirstOrDefault(
            s => s.State.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (state == null)
            return NotFound($"State '{name}' not found.");   // 404

        return Ok(state);                                     // 200 + JSON
    }

    // GET /api/states/summary  -> total for the whole USA
    [HttpGet("summary")]
    public async Task<IActionResult> GetUsaTotal()
    {
        var all = (await _data.GetDataAsync()).States;
        var total = new StateEducation
        {
            State = "United States (50 states + DC)",
            PublicSchools   = all.Sum(s => s.PublicSchools),
            SchoolDistricts = all.Sum(s => s.SchoolDistricts),
            Students        = all.Sum(s => s.Students),
            AllColleges     = all.Sum(s => s.AllColleges),
            PublicColleges  = all.Sum(s => s.PublicColleges),
            Public4Year     = all.Sum(s => s.Public4Year),
            Public2Year     = all.Sum(s => s.Public2Year),
        };
        return Ok(total);
    }
}
