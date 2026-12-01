# 01. Clean Architecture & Domain-Driven Design (DDD)

> **The Donkey & Soup Analogy**:
> Imagine you run a restaurant that serves gourmet soup.
> The **Domain** is the secret recipe: 2 carrots, 1 cup of broth, boil for 20 minutes at 100°C. That recipe is pure truth. It does not care if you cook it over wood fire, natural gas, or an induction stove. It does not care if you serve it in a ceramic bowl, a plastic cup, or deliver it via UberEats.
> 
> - **The Mistake Beginners Make**: Beginners write code where the secret soup recipe says: *"Open UberEats app on iPhone 15, connect to SQLite database table row 4, and boil carrots."* Now, if UberEats updates or SQLite is replaced with PostgreSQL, your soup recipe is destroyed!
> - **The Clean Architecture Way**: The soup recipe sits in a sealed vault (**Domain**). Outside the vault, workers (**Infrastructure** and **API**) adapt the world to the recipe, never the other way around.

---

## 1. The Big Picture: Why 4 Projects in Solution Explorer?

When you open `OrderSphere.sln`, you see 4 projects arranged like concentric circles:

```
src/
 ├── OrderSphere.Domain/          <-- [INNERMOST CORE] Pure business logic. Zero dependencies.
 ├── OrderSphere.Application/     <-- [USE CASES] Orchestrates commands, queries, MediatR.
 ├── OrderSphere.Infrastructure/  <-- [TOOLS] EF Core, Database, Disk, Email, External APIs.
 └── OrderSphere.Api/             <-- [ENTRYPOINT] HTTP Minimal APIs, Program.cs, Middleware.
```

### The Golden Dependency Rule
```
Presentation (Api)  ──>  Application  ──>  Domain
        │                      ▲
        ▼                      │
  Infrastructure ──────────────┘
```
- **Arrows point INWARD only.**
- `Domain` knows **NOTHING** about any other project. It doesn't know EF Core exists. It doesn't know HTTP exists. It doesn't even know what JSON is.
- `Application` knows about `Domain`, but does NOT know about EF Core, SQLite, or ASP.NET controllers.
- `Infrastructure` implements the interfaces defined by `Application` and `Domain`.
- `Api` is just the host that glues everything together at startup.

---

## 2. Concept A: Entities vs Value Objects (How to Do It in C#)

### What is a Value Object?
A Value Object is a piece of data that has **NO identity**. It is defined entirely by its values.
- If you have two $20 bills, you don't care which one is which. They are interchangeable.
- If you change the amount from $20 to $50, you didn't "edit" the $20 bill; you threw it away and picked up a $50 bill. Value objects are **immutable**.

#### How We Wrote It in C# ([Money.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Domain/Shared/Money.cs))
In C# 9+, we use `readonly record struct` because:
1. It is allocated on the stack (zero garbage collection overhead).
2. The compiler automatically gives it equality by value (`moneyA == moneyB` checks both amount and currency).

```csharp
public readonly record struct Money
{
    public decimal Amount { get; }
    public string Currency { get; }

    // 1. Private constructor: Nobody can create an invalid Money directly!
    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    // 2. Factory method with validation
    public static Result<Money> Create(decimal amount, string currency)
    {
        if (amount < 0)
            return Result.Failure<Money>(Error.Validation("Money.Negative", "Amount cannot be negative."));

        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3)
            return Result.Failure<Money>(Error.Validation("Money.InvalidCurrency", "Currency must be 3 letters (e.g. USD)."));

        return Result.Success(new Money(amount, currency.ToUpperInvariant()));
    }

    // 3. Operator Overloading: In C#, you can define what "+" does!
    // It prevents accidentally adding $10 USD to €10 EUR!
    public static Result<Money> operator +(Money left, Money right)
    {
        if (left.Currency != right.Currency)
            return Result.Failure<Money>(Error.Validation("Money.CurrencyMismatch", "Cannot add different currencies!"));

        return new Money(left.Amount + right.Amount, left.Currency);
    }
}
```

### What is an Entity?
An Entity has a persistent **Identity (ID)** that lasts forever, even if all its other fields change.
- A `Customer` entity named "Alice" with ID `cust_123` is still the same customer if she changes her name to "Alice Smith", her email, and her home address.
- In our code: [Entity.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Domain/Common/Entity.cs) defines `public TId Id { get; init; }` and overrides `Equals` and `GetHashCode` based strictly on `Id`.

---

## 3. Concept B: Strongly-Typed IDs (Stopping Bugs Before They Happen)

### The Beginner Trap: Primitive Obsession
Beginners use `Guid` for everything:
```csharp
// Look at this method:
public void CancelOrder(Guid orderId, Guid customerId, Guid productId);

// A developer calls it late at night:
CancelOrder(customerId, orderId, productId); // 💥 BUG! Arguments swapped!
```
The C# compiler happily compiles this because a `Guid` is a `Guid`. Your production database now attempts to find an order with a customer ID and corrupts user data!

### The C# Strongly-Typed ID Pattern
```csharp
public readonly record struct OrderId(Guid Value);
public readonly record struct CustomerId(Guid Value);
```
Now look at the method signature:
```csharp
public void CancelOrder(OrderId orderId, CustomerId customerId);

// If someone tries to pass customerId first:
CancelOrder(customerId, orderId); 
// 🛑 COMPILER ERROR: Cannot convert 'CustomerId' to 'OrderId'!
```
The bug is caught **instantly in the IDE** before your code is even run or committed!

---

## 4. Concept C: Aggregate Roots & Encapsulation

An **Aggregate Root** is the mother entity that protects a cluster of related objects.

### The Golden Rule of Aggregates
**Nothing from the outside world is allowed to modify child items directly.**

Look at [Order.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Domain/Orders/Order.cs):
```csharp
public sealed class Order : AggregateRoot<OrderId>
{
    // The private backing list: ONLY this class can add/remove from it!
    private readonly List<OrderItem> _items = new();

    // The public view: Read-only! Callers cannot do order.Items.Add(...)
    public IReadOnlyList<OrderItem> Items => _items.AsReadOnly();

    public OrderStatus Status { get; private set; }
    public Money TotalPrice { get; private set; }

    // HOW DO YOU ADD AN ITEM? Only through this method!
    public Result AddItem(Sku sku, Money unitPrice, int quantity)
    {
        // 1. Business Invariant Rule: Cannot modify order once placed
        if (Status != OrderStatus.Draft)
            return OrderErrors.CannotModifyNonDraft;

        // 2. Business Invariant Rule: Currency must match
        if (unitPrice.Currency != Currency)
            return OrderErrors.CurrencyMismatch;

        // 3. Add to private collection
        var item = OrderItem.Create(Id, sku, unitPrice, quantity);
        _items.Add(item);

        // 4. Recalculate total atomically!
        TotalPrice = CalculateTotalPrice();

        return Result.Success();
    }
}
```
If we allowed external code to do `order.Items.Add(...)`, someone would add an item without updating `TotalPrice`, or add items to an already cancelled order. The Aggregate Root guarantees your database can **never contain invalid state**.

---

## 5. Concept D: The Result Pattern (Ditching Exceptions for Business Rules)

In beginner C# tutorials, you often see:
```csharp
// ❌ BAD PRACTICE: Using exceptions for normal control flow
if (order.Status == OrderStatus.Shipped)
{
    throw new Exception("Cannot cancel shipped order!");
}
```

### Why is throwing exceptions bad here?
1. **Performance**: In .NET, throwing an exception forces the CLR runtime to pause, inspect the thread stack, capture local variable frames, and build a massive `StackTrace` string. It is **over 1,000 times slower** than returning a normal object.
2. **Hidden API Contracts**: A function returning `void` doesn't tell the caller what errors can happen. The caller has to guess what to `catch`.

### How We Implemented the Result Pattern
Look at [Result.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Domain/Common/Result.cs) and [Error.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Domain/Common/Error.cs):

```csharp
public class Result
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    protected Result(bool isSuccess, Error error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);
}

public class Result<TValue> : Result
{
    private readonly TValue? _value;

    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access value of a failed result.");

    public static Result<TValue> Success(TValue value) => new(value, true, Error.None);
    public static new Result<TValue> Failure(Error error) => new(default, false, error);
}
```

### How Callers Use It Cleanly:
```csharp
var result = order.Cancel("Changed mind");

if (result.IsFailure)
{
    // Handle the expected business reason gracefully
    Console.WriteLine($"Error {result.Error.Code}: {result.Error.Description}");
    return;
}

Console.WriteLine("Order cancelled successfully!");
```
Clean, explicit, high-performance, and safe.
