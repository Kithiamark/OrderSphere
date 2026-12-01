# 12. Mobile Client Resilience & Idempotency (iOS / Android)

> **The Donkey & Soup Analogy**:
> Imagine a customer ordering soup on their iPhone while riding an elevator:
> 1. The customer taps **"Place Order - Charge My Credit Card $50"**.
> 2. The phone sends the request to the restaurant server.
> 3. The restaurant server creates the order and charges the $50.
> 4. Right as the server sends back the receipt, the elevator doors shut: **the customer's phone loses cell signal!**
> 5. The phone displays: *"Network Error: Connection Timed Out"*.
> 6. The customer panicked, thinks the order failed, and taps **"Place Order"** a second time.
> 
> - **Without Idempotency**: The server charges another $50. The customer was charged **$100 for one bowl of soup** and leaves a furious 1-star review!
> - **With Idempotency**: The iPhone generates a unique tracking sticker (**Idempotency Key**) with the first tap. When the second tap arrives with the exact same sticker, the server says:
>   *"Hey! I already finished this exact order 2 seconds ago. Here is your receipt!"*
>   **No duplicate charge occurs.**

---

## 1. The Reality of Mobile Deployments (iOS / Android)

Desktop web browsers sit on stable high-speed Ethernet or home Wi-Fi.
Mobile apps running on iOS / Android operate in hostile network environments:
- High latency (cell towers switching between 5G, 4G, and 3G).
- Underground subways, tunnels, and elevators dropping packets mid-flight.
- Automatic background retries by HTTP networking libraries (e.g. `URLSession` on iOS or Retrofit on Android).

If your API is not **Idempotent**, mobile retries will create duplicate orders, duplicate payments, and corrupted inventory.

---

## 2. What is Idempotency?

An HTTP operation is **Idempotent** if making the same request 1 time or 100 times produces the **exact same outcome**.

| HTTP Method | Is it Naturally Idempotent? | Why? |
| :--- | :--- | :--- |
| **`GET /orders/123`** | **YES** | Reading data 10 times doesn't change the database. |
| **`PUT /orders/123`** | **YES** | Overwriting an address 10 times leaves the exact same address. |
| **`DELETE /orders/123`** | **YES** | Deleting an order 10 times leaves it deleted. |
| **`POST /orders`** | **NO! (Non-Idempotent)** | Calling `POST` 3 times creates **3 separate orders** in your database! |

To make `POST /orders` safe for mobile apps, we must implement the **Idempotency Key Pattern**.

---

## 3. How the Idempotency Key Pattern Works

1. When the iOS app user taps "Place Order", the iOS app generates a random UUID:
   `Idempotency-Key: e82f3a91-9c8d-4a1b-9e23-74b21d58291a`
2. The iOS app sends this UUID in the HTTP headers:
   ```http
   POST /api/v1/orders HTTP/1.1
   Host: api.ordersphere.com
   Idempotency-Key: e82f3a91-9c8d-4a1b-9e23-74b21d58291a
   Content-Type: application/json

   { "customerId": "...", "currency": "USD" }
   ```
3. When the server receives the request:
   - It checks an `IdempotentRequests` table or Redis for that key.
   - **If not found**: It executes the order creation, saves the result and HTTP status code in the database, and returns `201 Created`.
   - **If found**: It skips the handler entirely and returns the **previously cached response**!

---

## 4. How to Implement Idempotency Middleware in .NET 9 (Step-by-Step)

### Step 1: The Idempotency Record Table
```csharp
public sealed class IdempotentRequest
{
    public Guid Id { get; init; } // The Idempotency Key
    public string Name { get; init; } = string.Empty; // e.g. "CreateOrder"
    public DateTime CreatedOnUtc { get; init; }
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
}
```

### Step 2: The Idempotency Filter / Middleware
In ASP.NET Core Minimal APIs, we can use an `IEndpointFilter` to intercept requests cleanly:

```csharp
public sealed class IdempotencyFilter : IEndpointFilter
{
    private readonly ApplicationDbContext _dbContext;

    public IdempotencyFilter(ApplicationDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        // 1. Check if the mobile app provided an Idempotency-Key header
        if (!context.HttpContext.Request.Headers.TryGetValue("Idempotency-Key", out var headerValue) ||
            !Guid.TryParse(headerValue.FirstOrDefault(), out var idempotencyKey))
        {
            // If no idempotency key was sent, execute normally (e.g. for non-mobile web clients)
            return await next(context);
        }

        // 2. Look up the key in the database
        var existingRequest = await _dbContext.Set<IdempotentRequest>()
            .FirstOrDefaultAsync(r => r.Id == idempotencyKey, context.HttpContext.RequestAborted);

        if (existingRequest is not null)
        {
            // 🛑 CAUGHT A DUPLICATE RETRY!
            // Return the cached response immediately. Zero duplicate charges!
            return Results.Content(
                content: existingRequest.ResponseBody,
                contentType: "application/json",
                statusCode: existingRequest.StatusCode);
        }

        // 3. First time seeing this key: Execute the endpoint!
        var result = await next(context);

        // 4. If execution succeeded, save the response body for any future mobile retries
        if (result is IStatusCodeHttpResult statusCodeResult && statusCodeResult.StatusCode is >= 200 and < 300)
        {
            var idempotentEntry = new IdempotentRequest
            {
                Id = idempotencyKey,
                Name = context.HttpContext.Request.Path,
                CreatedOnUtc = DateTime.UtcNow,
                StatusCode = statusCodeResult.StatusCode ?? 200,
                ResponseBody = JsonSerializer.Serialize(result)
            };

            _dbContext.Add(idempotentEntry);
            await _dbContext.SaveChangesAsync(context.HttpContext.RequestAborted);
        }

        return result;
    }
}
```

### Step 3: Attaching It to Endpoints in C#
```csharp
group.MapPost("/", async (CreateOrderRequest request, ISender sender) =>
{
    var command = new CreateOrderCommand(request.CustomerId, request.Currency ?? "USD");
    var result = await sender.Send(command);
    return Results.Created($"/api/v1/orders/{result.Value}", new { orderId = result.Value });
})
.AddEndpointFilter<IdempotencyFilter>(); // 🛡️ Immune to mobile network retries!
```

---

## 5. Summary: What Your Mobile Team Needs From You

When delivering an API to iOS / Android engineers, follow these 3 golden rules:
1. **Always support `Idempotency-Key` headers on state-mutating `POST` requests**.
2. **Always return `X-Correlation-ID` in the response headers** so mobile crash reporters (Firebase Crashlytics, Sentry) can log the backend trace ID when reporting mobile errors.
3. **Use Standard HTTP Status Codes**:
   - `200 OK` / `201 Created` for success.
   - `400 Bad Request` with RFC 7807 problem details for validation errors.
   - `401 Unauthorized` for expired JWT tokens.
   - `409 Conflict` for state violations (e.g., trying to cancel an already shipped order).
