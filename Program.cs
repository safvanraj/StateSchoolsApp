// Program.cs = the starting point of the app.

var builder = WebApplication.CreateBuilder(args);

// Step 1: tell the app we are using Controllers (our API classes)
builder.Services.AddControllers();

// Step 1b: the service that fetches live data from the Education Data API
//          (one shared copy, so its 24-hour memory cache is shared too)
builder.Services.AddSingleton<StateSchoolsApp.Services.EducationDataService>();

var app = builder.Build();

// Step 2: serve the web page from the wwwroot folder (index.html)
app.UseDefaultFiles();
app.UseStaticFiles();

// Step 3: connect the URLs (like /api/states) to our controllers
app.MapControllers();

// Step 4: start the app
app.Run();
