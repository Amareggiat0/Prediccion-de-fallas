using PrediccionFallas;

var builder = WebApplication.CreateBuilder(args);
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var lecturas = new List<Lectura>(); // En memoria (luego se puede migrar a EF Core + PostgreSQL)

app.MapPost("/api/simular", (Parametros p) => Simulador.Simular(p));

app.MapPost("/api/lecturas", (Lectura l) =>
{
    lock (lecturas) lecturas.Add(l);
    return Results.Created("/api/lecturas", l);
});

app.MapGet("/api/lecturas", () => { lock (lecturas) return lecturas.ToList(); });

app.MapGet("/api/estado", () =>
{
    List<Lectura> copia; lock (lecturas) copia = lecturas.ToList();
    var d = Simulador.AcumularDano(copia);
    var carga = copia.Count > 0 ? copia[^1].Carga : 1.0;
    return new
    {
        horasTotales = copia.Sum(x => x.Horas),
        danoAcumulado = d,
        prediccion = Simulador.Simular(new Parametros(Carga: carga, DanoInicial: d))
    };
});

app.MapDelete("/api/lecturas", () => { lock (lecturas) lecturas.Clear(); return Results.NoContent(); });

app.Run();
