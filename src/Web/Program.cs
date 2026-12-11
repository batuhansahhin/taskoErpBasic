using Tasko.Web.Infrastructure;
using Tasko.Infrastructure.Data;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.AddServiceDefaults();

builder.AddKeyVaultIfConfigured();
builder.AddApplicationServices();
builder.AddInfrastructureServices();
builder.AddWebServices();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    await app.InitialiseDatabaseAsync();
}
else
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Sprint 7.14: her ortamda roller, boş çekirdek ve (ayar verilmişse) ilk Yönetici; geliştirmede seed sonrası no-op.
// Derleme sırasındaki OpenAPI üretimi (GetDocument.Insider) veritabanına bağlanmaz.
if (System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name != "GetDocument.Insider")
{
    await app.BootstrapAsync();
}

app.UseHttpsRedirection();
app.UseCors(WebCors.PolicyName);

app.UseFileServer();

app.MapOpenApi();
app.MapScalarApiReference();

// Hata fırlatmadan dönen uyarı yanıtlarını yazar; hata yakalayıcının dışında durur ki onun yanıtını da görsün.
app.UseMiddleware<BusinessRuleResponseLoggingMiddleware>();
app.UseExceptionHandler(options => { });

app.UseAuthentication();
app.UseAuthorization();
app.UsePasswordChangeGate();


app.MapDefaultEndpoints();
app.MapEndpoints(typeof(Program).Assembly);

app.MapFallbackToFile("index.html");

app.Run();
