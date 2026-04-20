using Thor.PunchOut.Demo.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddXmlSerializerFormatters();
builder.Services.AddHttpClient();
builder.Services.AddSingleton<PunchOutSessionStore>();

builder.Services.AddEndpointsApiExplorer();

var app = builder.Build();

app.UseRouting();
app.MapControllers();

app.MapGet("/", () => Results.Redirect("/api/buyer/test-page"));

app.Run();
