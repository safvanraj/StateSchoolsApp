namespace StateSchoolsApp.Models;

// One row of data = one US state.
public class StateEducation
{
    public string State { get; set; } = "";

    // K-12 (government / public schools)
    public int PublicSchools { get; set; }     // number of public schools
    public int SchoolDistricts { get; set; }   // number of school districts
    public int Students { get; set; }          // number of students

    // Colleges and universities
    public int AllColleges { get; set; }       // public + private
    public int PublicColleges { get; set; }    // government colleges/universities
    public int Public4Year { get; set; }       // public universities (4-year)
    public int Public2Year { get; set; }       // public community colleges (2-year)
}
