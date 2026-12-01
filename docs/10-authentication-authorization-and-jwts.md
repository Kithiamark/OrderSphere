# 10. Authentication, Authorization & JWTs

> **The Donkey & Soup Analogy**:
> Imagine a high-security airport lounge:
> - **Authentication (Who are you?)**: You show your passport at the door. The officer verifies your face matches your ID. You are Alice.
> - **Authorization (What are you allowed to do?)**: The officer checks your boarding pass:
>   - First Class Ticket? You can enter the VIP dining room and order steak (**Admin / SuperUser**).
>   - Economy Ticket? You can only enter the general seating area (**Standard User**).
> - **The JWT (The Holographic Wristband)**:
>   Instead of making the security guard call the national passport office in Washington D.C. every time you walk to the bathroom, they give you a sealed, tamper-proof holographic wristband (**JWT**). Any guard in the airport can look at the holographic seal with a UV light, verify it was stamped by the front desk, and let you in without making a single phone call!

---

## 1. What is a JWT (JSON Web Token)?

A JWT is a compact, URL-safe base64 string divided into **three parts separated by dots**:
`header.payload.signature`

```
eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkFsaWNlIiwicm9sZSI6IkFkbWluIiwiZXhwIjoxNTE2MjM5MDIyfQ.4pe_omqH...
```

### 1. Header (The Envelope)
Identifies the cryptographic algorithm used (e.g. `HMAC-SHA256` or `RSA-256`).
```json
{ "alg": "HS256", "typ": "JWT" }
```

### 2. Payload (The Claims / The Ticket)
Contains the user identity and permissions (**Claims**):
```json
{
  "sub": "b2c148-user-alice",
  "name": "Alice Smith",
  "role": "Customer",
  "email": "alice@example.com",
  "exp": 1733000000 // Expiration time in UTC epoch seconds
}
```

### 3. Cryptographic Signature (The Stamp of Authenticity)
```
Signature = HMACSHA256(base64(header) + "." + base64(payload), SecretKey)
```
- The server creates this signature using a secret private key known only to the server.
- **Why is it tamper-proof?**
  If a malicious user changes their role from `"Customer"` to `"Admin"` in the payload, the cryptographic signature no longer matches!
  The ASP.NET Core security middleware detects the mismatch in **0.01ms** and rejects the request with `401 Unauthorized`.

---

## 2. Stateless Authentication: Why Web APIs Love JWTs

In traditional old websites, servers used **Cookies & Session State**:
- When Alice logged in, the server created a session file in `C:\Sessions\alice.txt` on the server hard drive.
- *The Disaster with Microservices/Containers*: If you have 10 Docker API instances behind a load balancer, Alice logs in on Server 1. Her next request hits Server 2. Server 2 has no idea who Alice is, and logs her out!

**JWTs are 100% Stateless**:
- The token is stored on the client (browser / iOS app).
- Every HTTP request passes it in the header:
  `Authorization: Bearer <token>`
- Any container in your cluster can verify the signature using the shared secret key **without querying a database or sharing session memory!**

---

## 3. How to Protect Minimal APIs in .NET 9 (Step-by-Step)

### Step 1: Configure JWT Bearer in `Program.cs`
```csharp
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// 1. Add Authentication Services
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = "https://ordersphere.api",
            ValidAudience = "https://ordersphere.client",
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:SecretKey"]!))
        };
    });

// 2. Add Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireAdmin", policy => policy.RequireRole("Admin"));
});

var app = builder.Build();

// 3. Insert Middleware into HTTP pipeline (Order matters!)
app.UseAuthentication(); // Who are you?
app.UseAuthorization();  // Are you allowed here?
```

### Step 2: Securing Minimal API Endpoints
Look at how simple it is to secure routes:
```csharp
// Anyone can view the public catalog
app.MapGet("/api/v1/products", () => Results.Ok(products));

// ONLY logged-in users can create an order
app.MapPost("/api/v1/orders", async (CreateOrderRequest request, ISender sender, HttpContext httpContext) =>
{
    // Extract the authenticated CustomerId directly from the validated JWT claims!
    var customerIdString = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    var customerId = Guid.Parse(customerIdString!);

    var command = new CreateOrderCommand(customerId, request.Currency);
    var result = await sender.Send(command);

    return result.ToHttpResult();
})
.RequireAuthorization(); // 🔒 Requires valid JWT!

// ONLY users with the "Admin" role can run database backups
app.MapPost("/api/v1/admin/backup", async (IDatabaseBackupService backupService) =>
{
    var path = await backupService.CreateBackupAsync("/backups");
    return Results.Ok(new { backupPath = path });
})
.RequireAuthorization("RequireAdmin"); // 🔒 Requires "Admin" Role Policy!
```

If an unauthenticated request hits `/api/v1/orders`, ASP.NET immediately returns:
`HTTP 401 Unauthorized` without executing your business logic.

---

## 4. Where This Lives in `OrderSphere` (Implemented & Tested)

- **JWT Options & Validation**: [JwtOptions.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Auth/JwtOptions.cs) & [Program.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Program.cs)
- **Token Generation (HS256 via `JsonWebTokenHandler`)**: [JwtTokenService.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Auth/JwtTokenService.cs)
- **PBKDF2 Salted Password Store (Demo Users)**: [DemoUserStore.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Auth/DemoUserStore.cs)
- **Clean Architecture Identity Bridge (`ICurrentUser`)**: [ICurrentUser.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Common/Security/ICurrentUser.cs) -> [HttpContextCurrentUser.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Auth/HttpContextCurrentUser.cs)
- **Endpoints**: [AuthEndpoints.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Endpoints/AuthEndpoints.cs) (`/api/v1/auth/login`, `/api/v1/auth/me`), [OrdersEndpoints.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Endpoints/OrdersEndpoints.cs) (JWT + Ownership/IDOR protection), [AdminEndpoints.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Endpoints/AdminEndpoints.cs) (`RequireAdmin` policy on `/api/v1/admin/backups`)
- **Automated Tests**: [AuthAndAuthorizationTests.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/tests/OrderSphere.IntegrationTests/AuthAndAuthorizationTests.cs) & [CancelOrderCommandHandlerTests.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/tests/OrderSphere.UnitTests/Application/CancelOrderCommandHandlerTests.cs)
