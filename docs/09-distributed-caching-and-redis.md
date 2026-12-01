# 09. Distributed Caching & Redis

> **The Donkey & Soup Analogy**:
> Imagine a customer asks the kitchen waiter: *"What is the calorie count and allergen list for the 15-ingredient vegetable soup?"*
> - **Without Caching**: Every time a customer asks, the waiter runs to the store room, pulls out 15 jars, weighs each ingredient on a balance scale, calculates the math on a blackboard with a calculator (takes 4 minutes), and hands the customer the answer.
>   - If 1,000 customers ask that afternoon, the waiter does that exact same 4-minute calculation 1,000 times until collapsing from exhaustion.
> - **With Caching**: The waiter writes the calculated answer on a whiteboard right next to the cash register.
>   - When customer #2 asks, the waiter glances at the board and answers in **0.1 seconds**.

---

## 1. Why Do We Need Caching?

A relational database (SQL Server, PostgreSQL) reads and writes from storage disks and enforces strict ACID constraints.
Even with fast SSDs, reading from a database across a network socket takes **5ms to 20ms**.

**RAM (Memory) is 1,000x faster than disk**.
Accessing data in RAM takes **0.001ms (microseconds)**.

### In-Memory Cache vs Distributed Cache (Redis)
- **In-Memory Cache (`IMemoryCache`)**:
  Stores data in the RAM of the local .NET process.
  - *Problem*: If you have 3 servers running in Docker/Kubernetes behind a load balancer, Server 1 doesn't know what Server 2 cached! If an order is cancelled on Server 1, Server 2 still serves the old cached order.
- **Distributed Cache (Redis)**:
  A standalone, blazing-fast in-memory key-value data store that **all application instances share**.

```
                ┌───> [ OrderSphere API Instance 1 ] ───┐
Load Balancer ──┼───> [ OrderSphere API Instance 2 ] ───┼───> [ Shared Redis Cache (RAM) ]
                └───> [ OrderSphere API Instance 3 ] ───┘                │ (Cache Miss)
                                                                         ▼
                                                              [ PostgreSQL Database (Disk) ]
```

---

## 2. The Cache-Aside Pattern (How to Do It in C#)

The standard enterprise caching pattern is the **Cache-Aside Pattern**:
1. When a query arrives, check Redis first.
2. If the data is found (**Cache Hit**): Return it immediately. Database is never touched!
3. If the data is NOT found (**Cache Miss**):
   - Query the SQL database.
   - Store the result in Redis with a Time-To-Live expiration (e.g. 10 minutes).
   - Return the result to the caller.

### Implementation in C# using `IDistributedCache`:

```csharp
public sealed class GetOrderByIdQueryHandler : IQueryHandler<GetOrderByIdQuery, OrderResponse>
{
    private readonly IOrderRepository _repository;
    private readonly IDistributedCache _cache;

    public GetOrderByIdQueryHandler(IOrderRepository repository, IDistributedCache cache)
    {
        _repository = repository;
        _cache = cache;
    }

    public async Task<Result<OrderResponse>> Handle(GetOrderByIdQuery request, CancellationToken ct)
    {
        string cacheKey = $"orders:{request.OrderId}";

        // 1. Try to get from Redis Cache (sub-millisecond)
        byte[]? cachedData = await _cache.GetAsync(cacheKey, ct);
        if (cachedData is not null)
        {
            var cachedResponse = JsonSerializer.Deserialize<OrderResponse>(cachedData);
            return Result.Success(cachedResponse!);
        }

        // 2. Cache Miss: Query the real Database
        var order = await _repository.GetByIdAsync(new OrderId(request.OrderId), ct);
        if (order is null)
            return Result.Failure<OrderResponse>(OrderErrors.NotFound);

        var response = MapToResponse(order);

        // 3. Store in Redis for future requests (Expires in 15 minutes)
        var cacheOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(15),
            SlidingExpiration = TimeSpan.FromMinutes(5) // Extends life if frequently requested
        };

        byte[] serializedData = JsonSerializer.SerializeToUtf8Bytes(response);
        await _cache.SetAsync(cacheKey, serializedData, cacheOptions, ct);

        return Result.Success(response);
    }
}
```

---

## 3. The Hardest Problem in Computer Science: Cache Invalidation

> *"There are only two hard things in Computer Science: cache invalidation and naming things."* — Phil Karlton

If a user visits `GET /api/v1/orders/{id}`, the order is cached in Redis with status `"Draft"`.
Two seconds later, the user clicks **Cancel Order** (`POST /api/v1/orders/{id}/cancel`).
The database updates the order status to `"Cancelled"`.

**What happens if you forget cache invalidation?**
The user refreshes their browser. The request hits Redis, and Redis serves the stale cached data showing status `"Draft"`! The customer gets confused and complains.

### How to Invalidate the Cache in C#:
Inside the **Command Handler** that modifies state ([CancelOrderCommandHandler.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Orders/Commands/CancelOrder/CancelOrderCommandHandler.cs)):

```csharp
public async Task<Result> Handle(CancelOrderCommand request, CancellationToken ct)
{
    var order = await _orderRepository.GetByIdAsync(new OrderId(request.OrderId), ct);
    if (order is null)
        return OrderErrors.NotFound;

    var result = order.Cancel(request.Reason);
    if (result.IsFailure)
        return result;

    await _unitOfWork.SaveChangesAsync(ct);

    // 💥 CACHE INVALIDATION: Evict the stale record from Redis immediately!
    string cacheKey = $"orders:{request.OrderId}";
    await _cache.RemoveAsync(cacheKey, ct);

    return Result.Success();
}
```
Now, the next time someone requests the order, it triggers a clean cache miss and loads the updated `"Cancelled"` state from SQL.
