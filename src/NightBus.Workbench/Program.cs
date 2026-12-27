using System.Text.Json;
using NightBus.Core;
using NightBus.Workbench;

// The workbench: seeds, routes, assets and stories in a browser page, for whoever works on the game.
//   dotnet run --project src/NightBus.Workbench -c Release [-- --port 5180]
int port = 5180;
for (int i = 0; i < args.Length; i++)
    if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int p) && p is > 0 and < 65536) { port = p; i++; }
    else { Console.Error.WriteLine("usage: NightBus.Workbench [--port 5180]"); return 2; }

var repo = Repo.Find();
var builder = WebApplication.CreateSlimBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
// Only for this computer.
builder.WebHost.ConfigureKestrel(k => { k.ListenLocalhost(port); k.Limits.MaxRequestBodySize = 4 << 20; });
builder.Services.ConfigureHttpJsonOptions(o => { o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()); });
var app = builder.Build();
using var preview = new Preview(repo);
app.Lifetime.ApplicationStopping.Register(preview.Dispose);

app.Use(async (c, next) =>
{
    // A page from elsewhere must neither read what is here nor change it: no foreign name for this address, and for every
    // change a header that such a page cannot send without being asked first.
    if (!Guard.Allows(c.Request.Host.Value, c.Request.Method, c.Request.Headers["X-Workbench"], port)) { c.Response.StatusCode = 403; return; }
    c.Response.Headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'";
    c.Response.Headers.CacheControl = "no-cache";
    try { await next(); }
    catch (Exception e) when (e is StoryException or JsonException or ArgumentException or IOException or BadHttpRequestException && !c.Response.HasStarted)
    {
        c.Response.StatusCode = e is ConflictException ? 409 : 400;
        await c.Response.WriteAsJsonAsync(new { error = Words.Of(e.Message) });
    }
});
var files = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider { Mappings = { [".glb"] = "model/gltf-binary" } };
app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(repo.Web) });
app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(repo.Web) });
foreach (string folder in (string[])["modules", "textures"])
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(Path.Combine(repo.Assets, folder)), RequestPath = "/files/" + folder, ContentTypeProvider = files });

// ---- the game: streets, routes, assets
app.MapGet("/api/seed/{seed}", (ulong seed) => Streets.Describe(seed, RouteMaker.Make(seed)));
app.MapPost("/api/route", async (HttpRequest r) => { var f = await Body<RouteFile>(r); return Streets.Describe(f.Seed, f.Route); });
app.MapPost("/api/find", async (HttpRequest r) => Streets.Find(await Body<Wanted>(r)));
app.MapGet("/api/routes", repo.Routes);
app.MapPut("/api/routes/{id}", async (string id, HttpRequest r) => repo.KeepRoute(id, await Body<RouteFile>(r)));
app.MapGet("/api/assets", () => Library.List(repo));
app.MapPut("/api/review/{**id}", async (string id, HttpRequest r) => Library.Mark(repo, id, await Body<Review>(r)));

// ---- stories
var stories = new Stories(repo);
app.MapGet("/api/stories", stories.List);
app.MapGet("/api/stories/{id}", stories.Open);
app.MapPost("/api/stories/{id}", async (string id, HttpRequest r) => stories.Create(id, (await Body<NewStory>(r)).Title));
app.MapPut("/api/stories/{id}", async (string id, HttpRequest r) => stories.Keep(id, await Body<Manuscript>(r)));
app.MapPost("/api/stories/{id}/check", async (string id, HttpRequest r) => stories.Check(id, await Body<Manuscript>(r)));
app.MapGet("/api/words", stories.Vocabulary);

// ---- the game window
app.MapGet("/api/preview", () => preview.State);
app.MapPost("/api/preview", async (HttpRequest r) => preview.Show(await Body<PreviewOrder>(r)));
app.MapPost("/api/preview/stop", () => { preview.Stop(); return preview.State; });

try { await app.StartAsync(); }
catch (IOException e) { Console.Error.WriteLine($"{e.Message} Try --port."); return 1; }
Console.WriteLine($"工作台 Workbench: http://localhost:{port}   (Ctrl+C 結束 to stop)");
await app.WaitForShutdownAsync();
return 0;

static async Task<T> Body<T>(HttpRequest r) => await JsonSerializer.DeserializeAsync<T>(r.Body, RouteFile.Json) ?? throw new JsonException("nothing sent");
