# 11. The Transactional Outbox Pattern & Reliable Messaging

> **The Donkey & Soup Analogy**:
> Imagine a customer orders a bowl of soup for home delivery.
> The cook prepares the soup and writes the receipt in the restaurant register (**Step 1: Write to Database**).
> Then, the cook picks up their cell phone to call the delivery driver on their motorcycle (**Step 2: Send Message to RabbitMQ / Kafka / Email**).
> 
> Right as the cook dials the number, the phone battery dies and the cook slips and falls unconscious.
> - The receipt is in the register (**the order is in the database**).
> - The driver is never called (**the message is never sent**).
> - The customer waits 4 hours hungry, and the food rots on the counter.
> 
> **This is the "Dual-Write Disaster" in software.**

---

## 1. What is the Dual-Write Problem?

In modern microservices or event-driven systems, an operation usually requires doing two things:
1. Save state to a relational database (`UPDATE Orders SET Status = 'Paid'`).
2. Publish an event to a Message Broker or Third-Party API (e.g., publish `OrderPaidEvent` to RabbitMQ/Kafka, send confirmation email via SendGrid, notify warehouse).

```csharp
// ❌ THE DUAL-WRITE DISASTER (Bug Waiting to Happen):
public async Task Handle(MarkOrderAsPaidCommand command)
{
    // Step 1: Write to Database
    await _orderRepository.UpdateAsync(order);
    await _unitOfWork.SaveChangesAsync(); // <-- Saved!

    // What if the server crashes HERE?
    // What if AWS has a network blip HERE?
    // What if RabbitMQ is restarting HERE?

    // Step 2: Publish Event
    await _messageBus.PublishAsync(new OrderPaidEvent(order.Id)); // <-- Never executes!
}
```

If the process crashes between Step 1 and Step 2, your database says the order is paid, but the warehouse never packs the order and the customer never gets their email receipt.
Your distributed state is permanently out of sync.

---

## 2. The Solution: The Transactional Outbox Pattern

In relational databases (PostgreSQL, SQL Server, MySQL), you can save multiple tables in **ONE single atomic ACID transaction**:
Either **both** succeed, or **both** rollback.

Instead of trying to publish directly to RabbitMQ/Kafka/Email inside the HTTP request:
1. We create an **`OutboxMessages`** table in the same database!
2. Inside the exact same database transaction, we save:
   - The updated `Order`.
   - The serialized event as an `OutboxMessage` row (with `ProcessedOnUtc = NULL`).
3. An independent background worker polls `OutboxMessages` and delivers the events.

```mermaid
sequenceDiagram
    autonumber
    actor User as Customer
    participant API as API Handler
    participant DB as SQL Database
    participant Worker as Outbox Background Processor
    participant Bus as Message Broker (RabbitMQ / Kafka)

    User->>API: Submit Order
    rect rgb(230, 245, 230)
    Note over API,DB: ATOMIC SINGLE SQL TRANSACTION
    API->>DB: INSERT INTO Orders (...)
    API->>DB: INSERT INTO OutboxMessages (Event, Processed = NULL)
    API->>DB: COMMIT TRANSACTION!
    end
    API-->>User: 201 Created

    Note over Worker: Runs every 2 seconds in background
    Worker->>DB: SELECT * FROM OutboxMessages WHERE Processed IS NULL
    Worker->>Bus: Publish to RabbitMQ / Kafka
    Bus-->>Worker: Ack (Message Received)
    Worker->>DB: UPDATE OutboxMessages SET ProcessedOnUtc = NOW()
```

---

## 3. How to Implement the Outbox Pattern in C#

### Step 1: The Outbox Message Entity
```csharp
public sealed class OutboxMessage
{
    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty; // e.g. "OrderSphere.Domain.Orders.Events.OrderCreatedDomainEvent"
    public string Content { get; init; } = string.Empty; // JSON serialized payload
    public DateTime OccurredOnUtc { get; init; }
    public DateTime? ProcessedOnUtc { get; set; }
    public string? Error { get; set; }
}
```

### Step 2: Intercepting Domain Events in `DbContext.SaveChangesAsync`
Look at how Clean Architecture automates this. Before committing to SQL, EF Core grabs all Domain Events generated on Aggregates and dumps them into the Outbox table:

```csharp
public sealed class ApplicationDbContext : DbContext, IUnitOfWork
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // 1. Grab all aggregate roots that have uncommitted Domain Events
        var domainEvents = ChangeTracker
            .Entries<AggregateRoot<OrderId>>()
            .Select(x => x.Entity)
            .SelectMany(aggregate =>
            {
                var events = aggregate.DomainEvents.ToList();
                aggregate.ClearDomainEvents(); // Clear so they aren't processed twice
                return events;
            })
            .Select(domainEvent => new OutboxMessage
            {
                Id = Guid.NewGuid(),
                Type = domainEvent.GetType().Name,
                Content = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
                OccurredOnUtc = DateTime.UtcNow
            })
            .ToList();

        // 2. Add outbox messages to the exact same DbContext transaction!
        if (domainEvents.Count > 0)
        {
            await OutboxMessages.AddRangeAsync(domainEvents, cancellationToken);
        }

        // 3. Atomically commits both the Order changes AND the Outbox events!
        return await base.SaveChangesAsync(cancellationToken);
    }
}
```

### Step 3: The Background Polling Worker (`BackgroundService`)
In .NET, you can run a persistent background worker using `Microsoft.Extensions.Hosting.BackgroundService`:

```csharp
public sealed class ProcessOutboxMessagesJob : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ProcessOutboxMessagesJob> _logger;

    public ProcessOutboxMessagesJob(IServiceProvider serviceProvider, ILogger<ProcessOutboxMessagesJob> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();

                // 1. Fetch top 20 unprocessed messages
                var messages = await dbContext.OutboxMessages
                    .Where(m => m.ProcessedOnUtc == null)
                    .OrderBy(m => m.OccurredOnUtc)
                    .Take(20)
                    .ToListAsync(stoppingToken);

                foreach (var message in messages)
                {
                    try
                    {
                        // 2. Publish to RabbitMQ / Kafka / MediatR Notification
                        // Type.GetType(...) allows deserializing back to the original domain event
                        var eventType = Type.GetType(message.Type);
                        var domainEvent = JsonSerializer.Deserialize(message.Content, eventType!);
                        
                        await publisher.Publish(domainEvent!, stoppingToken);

                        // 3. Mark processed!
                        message.ProcessedOnUtc = DateTime.UtcNow;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to publish outbox message {Id}", message.Id);
                        message.Error = ex.Message;
                    }
                }

                await dbContext.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing outbox messages");
            }

            // Wait 2 seconds before checking again
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }
}
```

### Why this is completely bulletproof:
- If the server loses power while saving the order: **Both the order and outbox message rollback. No ghost event is sent.**
- If RabbitMQ is down when the background worker runs: **The message stays in `OutboxMessages` with `ProcessedOnUtc = NULL`. The worker will retry every 2 seconds until RabbitMQ comes back online!**
- You get **Guaranteed At-Least-Once Delivery**.
