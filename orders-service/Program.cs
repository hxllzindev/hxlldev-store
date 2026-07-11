using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using orders_service.Data;
using orders_service.Domain;
using orders_service.Kafka;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 64 * 1024;
});

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    var dbPassword = builder.Configuration["POSTGRES_PASSWORD"]
        ?? throw new InvalidOperationException("POSTGRES_PASSWORD is required");
    connectionString = new NpgsqlConnectionStringBuilder
    {
        Host = builder.Configuration["POSTGRES_HOST"] ?? "postgres",
        Port = 5432,
        Database = builder.Configuration["POSTGRES_DB"] ?? "orders_db",
        Username = builder.Configuration["POSTGRES_USER"] ?? "saga",
        Password = dbPassword
    }.ConnectionString;
}

// Configurar PostgreSQL
builder.Services.AddDbContext<OrderDbContext>(options =>
    options.UseNpgsql(connectionString));

// Registrar serviços Kafka
builder.Services.AddSingleton<KafkaProducer>();
builder.Services.AddHostedService<SagaOrchestrator>();

var app = builder.Build();

var apiKey = builder.Configuration["HXLL_API_KEY"];
if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Length < 24)
    throw new InvalidOperationException("HXLL_API_KEY must contain at least 24 characters");

var browserSession = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
const string browserCookie = "HxllDashboardSession";

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Cross-Origin-Opener-Policy"] = "same-origin";
    context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
    context.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; base-uri 'none'; connect-src 'self'; font-src 'self'; form-action 'self'; " +
        "frame-ancestors 'none'; img-src 'none'; object-src 'none'; script-src 'self'; style-src 'self'";

    if (context.Request.Path == "/" || context.Request.Path == "/index.html" ||
        context.Request.Path.StartsWithSegments("/orders"))
    {
        context.Response.Headers.CacheControl = "no-store";
    }

    if (HttpMethods.IsGet(context.Request.Method) &&
        (context.Request.Path == "/" || context.Request.Path == "/index.html"))
    {
        context.Response.Cookies.Append(browserCookie, browserSession, new CookieOptions
        {
            HttpOnly = true,
            Secure = context.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true
        });
    }

    await next();
});

app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments("/orders"))
    {
        await next();
        return;
    }

    var suppliedKey = context.Request.Headers["X-API-Key"].ToString();
    var hasApiKey = ApiKeyMatches(apiKey, suppliedKey);
    var suppliedSession = context.Request.Cookies[browserCookie] ?? string.Empty;
    var fetchSite = context.Request.Headers["Sec-Fetch-Site"].ToString();
    var expectedOrigin = $"{context.Request.Scheme}://{context.Request.Host}";
    var suppliedOrigin = context.Request.Headers["Origin"].ToString();
    var originIsValid = !HttpMethods.IsPost(context.Request.Method) ||
        string.Equals(expectedOrigin, suppliedOrigin, StringComparison.OrdinalIgnoreCase);
    var hasBrowserSession = string.Equals(fetchSite, "same-origin", StringComparison.Ordinal) &&
        originIsValid && ApiKeyMatches(browserSession, suppliedSession);

    if (!hasApiKey && !hasBrowserSession)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Credencial inválida" });
        return;
    }

    await next();
});

// Endpoint para criar pedido
app.MapPost("/orders", async (CreateOrderRequest request, OrderDbContext db, KafkaProducer kafka) =>
{
    try
    {
        var customerId = string.IsNullOrWhiteSpace(request.CustomerId) ? "demo-customer" : request.CustomerId.Trim();
        var requestWithDefault = request with { CustomerId = customerId };

        var validationError = ValidateOrder(requestWithDefault);
        if (validationError is not null)
            return Results.BadRequest(new { error = validationError });

        var orderId = Guid.NewGuid();

        // Salvar evento no banco (Event Sourcing)
        var evt = new OrderEvent
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            EventType = "PedidoCriado",
            Data = JsonSerializer.Serialize(requestWithDefault),
            Timestamp = DateTime.UtcNow
        };

        db.Events.Add(evt);
        await db.SaveChangesAsync();

        // Publicar no Kafka (sem esperar, para não travar)
        try
        {
            var message = JsonSerializer.Serialize(new
            {
                orderId = orderId.ToString(),
                customerId = requestWithDefault.CustomerId,
                items = requestWithDefault.Items
            });

            await kafka.ProduceAsync("order-created", orderId.ToString(), message);
        }
        catch (Exception)
        {
            Console.Error.WriteLine("Falha interna ao publicar evento de pedido.");
            // Não falha a requisição se Kafka falhar - o evento foi salvo no banco
        }

        return Results.Created($"/orders/{orderId}", new
        {
            orderId,
            status = "pendente",
            message = "Pedido criado e enviado para processamento"
        });
    }
    catch (Exception)
    {
        Console.Error.WriteLine("Falha interna ao criar pedido.");
        return Results.Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Erro ao criar pedido");
    }
});

// Endpoint para consultar status do pedido
app.MapGet("/orders/{orderId}", async (string orderId, OrderDbContext db) =>
{
    try
    {
        // Validar formato GUID
        if (!Guid.TryParse(orderId, out var parsedOrderId))
            return Results.BadRequest(new { error = "orderId deve ser um GUID válido" });

        var events = await db.Events
            .Where(e => e.OrderId == parsedOrderId)
            .OrderBy(e => e.Timestamp)
            .ToListAsync();

        if (events.Count == 0)
            return Results.NotFound(new { error = "Pedido não encontrado" });

        return Results.Ok(events.Select(e => new
        {
            e.EventType,
            e.Timestamp
        }));
    }
    catch (Exception)
    {
        Console.Error.WriteLine("Falha interna ao consultar pedido.");
        return Results.Problem(statusCode: StatusCodes.Status500InternalServerError, title: "Erro ao consultar pedido");
    }
});

app.UseDefaultFiles();
app.UseStaticFiles();

app.Run();

static string? ValidateOrder(CreateOrderRequest request)
{
    if (!Regex.IsMatch(request.CustomerId, "^[A-Za-z0-9_-]{1,64}$"))
        return "customerId deve ser um identificador pseudônimo de 1 a 64 caracteres";

    if (request.Items is null || request.Items.Count != 1)
        return "Este ambiente de demonstração aceita exatamente um item por pedido";

    var item = request.Items[0];
    if (string.IsNullOrWhiteSpace(item.ProductId) ||
        !Regex.IsMatch(item.ProductId, "^[A-Za-z0-9_-]{1,64}$"))
        return "productId inválido";

    if (item.Quantity is < 1 or > 100)
        return "quantity deve estar entre 1 e 100";

    return null;
}

static bool ApiKeyMatches(string expected, string supplied)
{
    var expectedBytes = Encoding.UTF8.GetBytes(expected);
    var suppliedBytes = Encoding.UTF8.GetBytes(supplied);
    return expectedBytes.Length == suppliedBytes.Length &&
           CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
}

// Models
record CreateOrderRequest(string CustomerId, List<OrderItem> Items);
record OrderItem(string ProductId, int Quantity);
