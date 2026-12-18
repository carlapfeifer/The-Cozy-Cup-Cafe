using Capstone.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCatalogue();

var app = builder.Build();
app.MapCatalogue();
app.MapGet("/", () => Results.Redirect("/items"));
app.Run();