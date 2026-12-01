# 02. CQRS, MediatR & Pipeline Behaviors

> **The Donkey & Soup Analogy**:
> Imagine a chaotic restaurant kitchen with 20 waiters and 10 cooks.
> - **Without CQRS / MediatR**: Waiters run directly into the kitchen, grab pans from cooks, rummage through the refrigerator, and yell at the dishwasher. If a cook moves the salt shaker, 15 waiters crash into each other.
> - **With CQRS / MediatR**:
>   - There is a serving hatch window (**MediatR**).
>   - If a customer wants food cooked (**Command**), the waiter writes an order ticket and slides it through the hatch.
>   - If a customer asks *"What is today's soup?"* (**Query**), the waiter reads the printed menu on the wall without bothering the kitchen at all.
>   - At the hatch, a security inspector (**Pipeline Behavior**) checks every ticket for typos or illegible handwriting before handing it to a cook.

---

## 1. What is CQRS? (Command Query Responsibility Segregation)

In traditional, naive web development, developers build "God Services":
```csharp
// ❌ The God Class Anti-Pattern:
public class OrderService
{
    public void CreateOrder(...) { ... }
    public void CancelOrder(...) { ... }
    public void ShipOrder(...) { ... }
    public OrderDto GetOrderById(...) { ... }
    public List<OrderDto> SearchOrders(...) { ... }
    public decimal GetMonthlyRevenueReport(...) { ... }
    // ... 40 more methods ...
}
```
Within 6 months, `OrderService.cs` has 4,000 lines of code, 25 constructor dependencies, and touching any line breaks 10 other features.

**CQRS solves this by splitting responsibilities into two separate channels**:

```
                       ┌───> Command Handler (Write: Aggregates, Transactions, Rules)
API  ──> MediatR ──────┤
                       └───> Query Handler (Read: High-speed SQL, Projections, DTOs)
```

| Type | Purpose | Modifies Database? | What it Returns |
| :--- | :--- | :--- | :--- |
| **Command** | Change state (`CreateOrder`, `CancelOrder`) | **YES** | `Result` or `Result<Guid>` (the created ID) |
| **Query** | Retrieve data (`GetOrderById`, `GetOrderSummary`) | **NEVER** | `Result<OrderResponse>` or `Result<OrderSummaryDto>` |

---

## 2. MediatR: How Commands & Queries Work in C#

### Step 1: Define the "Command Ticket"
A command is just a plain C# `record` carrying data. It implements `ICommand` (which inherits `MediatR.IRequest<Result<T>>`).

Look at [CreateOrderCommand.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Orders/Commands/CreateOrder/CreateOrderCommand.cs):
```csharp
// Pure data container. No logic!
public sealed record CreateOrderCommand(
    Guid CustomerId,
    string Currency
) : ICommand<Result<Guid>>;
```

### Step 2: Write the "Security Guard" (FluentValidation)
Before the command reaches business logic, we define validation rules.
Look at [CreateOrderCommandValidator.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Orders/Commands/CreateOrder/CreateOrderCommandValidator.cs):
```csharp
public sealed class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        // Rule: CustomerId cannot be an empty GUID
        RuleFor(x => x.CustomerId)
            .NotEmpty().WithMessage("CustomerId is required.");

        // Rule: Currency must be exactly 3 uppercase letters
        RuleFor(x => x.Currency)
            .NotEmpty()
            .Length(3).WithMessage("Currency must be a 3-letter ISO code.")
            .Matches("^[A-Z]{3}$").WithMessage("Currency must contain only uppercase letters.");
    }
}
```

### Step 3: Write the "Cook" (Command Handler)
The handler is a focused class with exactly **ONE** job: execute this specific command.
Look at [CreateOrderCommandHandler.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Orders/Commands/CreateOrder/CreateOrderCommandHandler.cs):
```csharp
public sealed class CreateOrderCommandHandler 
    : ICommandHandler<CreateOrderCommand, Result<Guid>>
{
    private readonly IOrderRepository _orderRepository;
    private readonly IUnitOfWork _unitOfWork;

    public CreateOrderCommandHandler(IOrderRepository orderRepository, IUnitOfWork unitOfWork)
    {
        _orderRepository = orderRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> Handle(CreateOrderCommand request, CancellationToken ct)
    {
        // 1. Create domain entity (runs business validation)
        var orderResult = Order.Create(new CustomerId(request.CustomerId), request.Currency);
        if (orderResult.IsFailure)
            return Result.Failure<Guid>(orderResult.Error);

        var order = orderResult.Value;

        // 2. Add to repository
        await _orderRepository.AddAsync(order, ct);

        // 3. Commit transaction via Unit of Work
        await _unitOfWork.SaveChangesAsync(ct);

        // 4. Return created Order ID
        return Result.Success(order.Id.Value);
    }
}
```

### Step 4: Dispatching from the Minimal API Endpoint
Look how clean the API route is in [OrdersEndpoints.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Endpoints/OrdersEndpoints.cs):
```csharp
group.MapPost("/", async (CreateOrderRequest request, ISender sender, CancellationToken ct) =>
{
    var command = new CreateOrderCommand(request.CustomerId, request.Currency ?? "USD");
    
    // ONE line of dispatch: MediatR routes it to the handler!
    var result = await sender.Send(command, ct);

    if (result.IsFailure)
        return result.ToHttpResult(); // Returns 400 Bad Request with RFC 7807 problem details

    return Results.Created($"/api/v1/orders/{result.Value}", new { orderId = result.Value });
});
```

---

## 3. MediatR Pipeline Behaviors: Intercepting Everything

Imagine you have 50 commands in your application.
Do you want to write a `try/catch` and stopwatch timer inside all 50 handlers? **No!**

MediatR allows you to define **Pipeline Behaviors** (the decorator pattern in C#):
Any command or query sent via `sender.Send(...)` passes through your behaviors like layers of an onion:

```mermaid
flowchart TD
    Req["Incoming Command / Query"] --> Val["ValidationBehavior (Inspects FluentValidation)"]
    Val -->|Fails validation| ShortCircuit["Return 400 Validation Error immediately"]
    Val -->|Passes| Log["LoggingBehavior (Starts timer & log scope)"]
    Log --> Hand["Target Handler (CreateOrderCommandHandler)"]
    Hand --> LogReturn["Logs execution time in ms"]
    LogReturn --> ValReturn["Returns Result to API"]
```

### How We Implemented ValidationBehavior in C#
Look at [ValidationBehavior.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Application/Common/Behaviors/ValidationBehavior.cs):
```csharp
public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result
{
    private readonly IEnumerable<IValidator<TRequest>> _validators;

    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken ct)
    {
        if (!_validators.Any())
            return await next(); // No validator for this command? Proceed!

        var context = new ValidationContext<TRequest>(request);

        // Run all validators registered for this command
        var validationFailures = await Task.WhenAll(
            _validators.Select(v => v.ValidateAsync(context, ct)));

        var errors = validationFailures
            .SelectMany(r => r.Errors)
            .Where(f => f != null)
            .Select(f => Error.Validation(f.PropertyName, f.ErrorMessage))
            .Distinct()
            .ToArray();

        if (errors.Length > 0)
        {
            // STOP! Don't call handler. Return validation error result immediately!
            return CreateValidationResult<TResponse>(errors[0]);
        }

        // Passed validation! Proceed to handler
        return await next();
    }
}
```

### The Power of this Architecture:
If a user sends `currency: "TOOLONG"`, `ValidationBehavior` rejects it instantly in **0.1ms**.
Your database connection is never opened. Your domain aggregate is never loaded. Your server resources are 100% protected.
