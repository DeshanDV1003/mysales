using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using MySales.Infrastructure;
using MySales.Core;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);

// Db
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// Auth (JWT)
var jwtKey = builder.Configuration["Jwt:Key"]!;
var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
builder.Services.AddAuthentication(o =>
{
    o.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    o.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(o =>
{
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidateAudience = true, ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = key
    };
});

builder.Services.AddAuthorization();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddCors(p => p.AddDefaultPolicy(pb => pb.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

var app = builder.Build();
app.UseCors();
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

// Minimal API endpoints

// Seed admin (first run helper)
app.MapPost("/api/dev/seed-admin", async (AppDbContext db, IPasswordHasher<User> hasher) =>
{
    if (await db.Users.AnyAsync()) return Results.Ok("Users exist");
    var u = new User { Email = "admin@mysales.local", FullName = "Administrator", Role = "Admin" };
    u.PasswordHash = hasher.HashPassword(u, "Admin@123");
    db.Users.Add(u);
    await db.SaveChangesAsync();
    return Results.Ok("Seeded admin: admin@mysales.local / Admin@123");
});

// Auth
app.MapPost("/api/auth/login", async (AppDbContext db, IPasswordHasher<User> hasher, LoginDto dto) =>
{
    var user = await db.Users.FirstOrDefaultAsync(x => x.Email == dto.Email && x.IsActive);
    if (user is null) return Results.Unauthorized();

    var res = hasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password);
    if (res == PasswordVerificationResult.Failed) return Results.Unauthorized();

    var token = JwtHelper.CreateToken(user, builder.Configuration);
    return Results.Ok(new { token, user = new { user.Id, user.Email, user.FullName, user.Role } });
});

app.MapPost("/api/auth/signup", async (AppDbContext db, IPasswordHasher<User> hasher, SignupDto dto) =>
{
    if (await db.Users.AnyAsync(x => x.Email == dto.Email)) return Results.Conflict("Email exists");
    var u = new User { Email = dto.Email, FullName = dto.FullName, Role = dto.Role ?? "Sales" };
    u.PasswordHash = hasher.HashPassword(u, dto.Password);
    db.Users.Add(u);
    await db.SaveChangesAsync();
    return Results.Created($"/api/users/{u.Id}", new { u.Id });
});

// Users CRUD (Admin)
app.MapGet("/api/users", async (AppDbContext db) => await db.Users.OrderBy(x=>x.Id).ToListAsync()).RequireAuthorization();
app.MapGet("/api/users/{id:int}", async (AppDbContext db, int id) => await db.Users.FindAsync(id) is { } u ? Results.Ok(u) : Results.NotFound()).RequireAuthorization();
app.MapPut("/api/users/{id:int}", async (AppDbContext db, int id, User u) =>
{
    var cur = await db.Users.FindAsync(id); if (cur is null) return Results.NotFound();
    cur.FullName = u.FullName; cur.Role = u.Role; cur.IsActive = u.IsActive;
    await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();
app.MapDelete("/api/users/{id:int}", async (AppDbContext db, int id) =>
{
    var cur = await db.Users.FindAsync(id); if (cur is null) return Results.NotFound();
    db.Users.Remove(cur); await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();

// Customers
app.MapGet("/api/customers", async (AppDbContext db) => await db.Customers.OrderBy(x=>x.Name).ToListAsync()).RequireAuthorization();
app.MapPost("/api/customers", async (AppDbContext db, Customer c) => { db.Customers.Add(c); await db.SaveChangesAsync(); return Results.Created($"/api/customers/{c.Id}", c); }).RequireAuthorization();
app.MapPut("/api/customers/{id:int}", async (AppDbContext db, int id, Customer c) =>
{
    var cur = await db.Customers.FindAsync(id); if (cur is null) return Results.NotFound();
    cur.Code = c.Code; cur.Name = c.Name; cur.Phone = c.Phone; cur.Address = c.Address; cur.IsActive = c.IsActive;
    await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();
app.MapDelete("/api/customers/{id:int}", async (AppDbContext db, int id) =>
{
    var cur = await db.Customers.FindAsync(id); if (cur is null) return Results.NotFound();
    db.Remove(cur); await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();

// Items
app.MapGet("/api/items", async (AppDbContext db) => await db.Items.OrderBy(x=>x.Name).ToListAsync()).RequireAuthorization();
app.MapPost("/api/items", async (AppDbContext db, Item i) => { db.Items.Add(i); await db.SaveChangesAsync(); return Results.Created($"/api/items/{i.Id}", i); }).RequireAuthorization();
app.MapPut("/api/items/{id:int}", async (AppDbContext db, int id, Item i) =>
{
    var cur = await db.Items.FindAsync(id); if (cur is null) return Results.NotFound();
    cur.Code = i.Code; cur.Name = i.Name; cur.Price = i.Price; cur.Stock = i.Stock; cur.IsActive = i.IsActive;
    await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();
app.MapDelete("/api/items/{id:int}", async (AppDbContext db, int id) =>
{
    var cur = await db.Items.FindAsync(id); if (cur is null) return Results.NotFound();
    db.Remove(cur); await db.SaveChangesAsync(); return Results.NoContent();
}).RequireAuthorization();

// Invoices
app.MapPost("/api/invoices", async (AppDbContext db, InvoiceCreateDto dto) =>
{
    // price from items; stock reduce
    var customer = await db.Customers.FindAsync(dto.CustomerId);
    if (customer is null) return Results.BadRequest("Customer invalid");

    var inv = new Invoice { CustomerId = dto.CustomerId, Date = DateTime.UtcNow, Number = $"INV-{DateTime.UtcNow:yyyyMMddHHmmss}" };

    decimal total = 0m;
    foreach (var l in dto.Lines)
    {
        var item = await db.Items.FindAsync(l.ItemId);
        if (item is null) return Results.BadRequest($"Item {l.ItemId} invalid");
        if (item.Stock < l.Qty) return Results.BadRequest($"Insufficient stock for {item.Code}");
        var price = item.Price;
        inv.Lines.Add(new InvoiceLine { ItemId = item.Id, Qty = l.Qty, Price = price });
        item.Stock -= l.Qty;
        total += l.Qty * price;
    }
    inv.Total = total;

    db.Invoices.Add(inv);
    await db.SaveChangesAsync();
    return Results.Created($"/api/invoices/{inv.Id}", inv);
}).RequireAuthorization();

app.MapGet("/api/invoices/summary", async (AppDbContext db) =>
    await db.Invoices
        .OrderByDescending(x => x.Date)
        .Select(x => new { x.Id, x.Number, x.Date, Customer = x.Customer!.Name, x.Total, Lines = x.Lines.Count })
        .ToListAsync()
).RequireAuthorization();

app.Run();

record LoginDto(string Email, string Password);
record SignupDto(string Email, string FullName, string Password, string? Role);
record InvoiceCreateDto(int CustomerId, List<InvoiceCreateLine> Lines);
record InvoiceCreateLine(int ItemId, decimal Qty);

static class JwtHelper
{
    public static string CreateToken(User user, IConfiguration cfg)
    {
        var issuer = cfg["Jwt:Issuer"];
        var audience = cfg["Jwt:Audience"];
        var key = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new[]
        {
            new System.Security.Claims.Claim("sub", user.Id.ToString()),
            new System.Security.Claims.Claim("email", user.Email),
            new System.Security.Claims.Claim("name", user.FullName),
            new System.Security.Claims.Claim("role", user.Role ?? "Sales")
        };

        var token = new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(
            issuer, audience, claims,
            expires: DateTime.UtcNow.AddHours(8), signingCredentials: creds);

        return new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().WriteToken(token);
    }
}
