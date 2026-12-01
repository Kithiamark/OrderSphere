# 08. Database Indexing, B-Trees & Query Performance

> **The Donkey & Soup Analogy**:
> Imagine a cookbook with 1,000,000 soup recipes spanning 50,000 pages, but with **no index or table of contents** at the back.
> If a customer asks: *"Do you have a recipe for French Onion Soup?"*, you have to start on Page 1 and read every single page one-by-one until you find it on Page 482,910!
> - Reading every page takes **45 minutes** (**Table Scan / Full Scan**).
> - If 500 customers ask at the same time, the restaurant grinds to a complete halt.
> 
> Now, imagine the back of the book has an **alphabetized index**:
> You jump directly to the letter **F**, look at **French Onion**, see `Page 482,910`, and flip right to it in **0.5 seconds** (**Index Seek**).
> **A database index is that alphabetized index at the back of the book.**

---

## 1. What Happens When a Database Table Grows?

When you test an app on your laptop with 10 orders, every query feels instantaneous. Even terrible SQL queries run in 1 millisecond.
**In production, data volume changes everything**:

```
10 rows       --> Table Scan takes 0.001 ms (Nobody notices)
10,000 rows   --> Table Scan takes 15 ms
1,000,000 rows --> Table Scan takes 4,500 ms (API times out!)
```

If your query takes 4.5 seconds and runs 100 times per minute, your database CPU hits 100%, connection pool threads get blocked, and your entire application crashes.

---

## 2. Under the Hood: How B-Trees Work

Databases store indexes using a data structure called a **Balanced Tree (B-Tree)**:

```
                         [ M ]                <-- Root Node (Page)
                        /     \
             [ D | H ]           [ P | T ]     <-- Intermediate Nodes
            /    |    \         /    |    \
         [A-C] [E-G] [I-L]   [N-O] [Q-S] [U-Z] <-- Leaf Nodes (Pointers to table rows)
```

### The Math: Logarithmic Search vs Linear Scan
- In a **Table Scan (Linear Search)** of 1,000,000 rows, the engine inspects up to **1,000,000 pages** from disk.
- In a **B-Tree Index Seek**, finding a row in 1,000,000 records takes only:
  $$\log_2(1,000,000) \approx 20 \text{ comparisons!}$$
  On disk, with page branching, the engine touches only **3 or 4 page reads** to pinpoint the exact record!

---

## 3. Clustered vs Non-Clustered Indexes

### A. Clustered Index (The Physical Sorting Order)
- A table can have **ONLY ONE** clustered index.
- The actual rows on the hard drive are physically stored in the exact order of the clustered index.
- **Example**: In a dictionary, words are physically arranged alphabetically from A to Z. The dictionary itself *is* the clustered index.
- In EF Core / SQL, the **Primary Key (`Id`)** is automatically made the Clustered Index.

### B. Non-Clustered Index (The Separate Lookup Book)
- You can have multiple non-clustered indexes (e.g. on `CustomerId`, `Status`, `CreatedAtUtc`).
- A non-clustered index is stored in a separate area of disk.
- The leaf nodes of the B-Tree do not contain the full table row; they contain the indexed value and a **pointer** (the Clustered Key ID) back to the actual table row.

---

## 4. The "Covering Index" (Maximum Query Speed)

Imagine this query:
```sql
SELECT Id, Status, TotalPrice_Amount
FROM Orders
WHERE CustomerId = @CustomerId;
```
If you only have an index on `CustomerId`:
1. The engine seeks the B-Tree index on `CustomerId` to find matching rows.
2. But the index only has `CustomerId` and `Id`. It does NOT have `TotalPrice_Amount`.
3. The engine has to perform a **Key Lookup / Bookmark Lookup**: it jumps to the main table pages on disk to fetch the missing `TotalPrice_Amount` column for every single row.
4. If a customer has 5,000 orders, jumping back and forth to disk 5,000 times destroys performance!

### The Solution: A Covering Index with Included Columns
In EF Core or SQL:
```sql
CREATE INDEX IX_Orders_CustomerId_Covering
ON Orders (CustomerId)
INCLUDE (Status, TotalPrice_Amount);
```
- Now, the index leaf nodes contain `CustomerId`, `Status`, and `TotalPrice_Amount` all in one place!
- The engine satisfies the entire query **directly from the index without ever touching the underlying table pages**. This is the fastest query possible in relational databases.

---

## 5. How to Configure Indexes in EF Core (How to Do It in C#)

Look at how we configure indexes in Clean Architecture inside [OrderConfiguration.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Infrastructure/Data/Configurations/OrderConfiguration.cs):

```csharp
public class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.HasKey(o => o.Id);

        // 1. Single Column Index: Speeds up customer lookup
        builder.HasIndex(o => o.CustomerId)
               .HasDatabaseName("IX_Orders_CustomerId");

        // 2. Composite Index: Speeds up queries filtering by Customer AND Status
        // Example: "Find all Pending orders for Customer Alice"
        builder.HasIndex(o => new { o.CustomerId, o.Status })
               .HasDatabaseName("IX_Orders_CustomerId_Status");

        // 3. Descending Sort Index: Speeds up "Latest Orders" dashboards
        // Example: "SELECT * FROM Orders WHERE CustomerId = @Id ORDER BY CreatedAtUtc DESC"
        builder.HasIndex(o => new { o.CustomerId, o.CreatedAtUtc })
               .IsDescending(false, true)
               .HasDatabaseName("IX_Orders_CustomerId_CreatedAtUtc");
    }
}
```

---

## 6. The Index Trade-Off (Why Not Index Every Column?)

Beginners sometimes say: *"If indexes make queries fast, let's index every single column!"*

### The Cost of an Index:
1. **Slows Down Writes (`INSERT`, `UPDATE`, `DELETE`)**:
   - Every time you insert a new order, the database must write to the main table, AND it must update all 5 B-Tree indexes on disk, rebalancing tree nodes.
2. **Consumes Disk and RAM**:
   - Indexes must be cached in memory (RAM buffer pool) to be fast. If you have 20 indexes, your RAM runs out and queries start thrashing the disk.

**Rule of Thumb**:
- Index foreign keys (`CustomerId`, `OrderId`).
- Index columns used frequently in `WHERE`, `JOIN`, and `ORDER BY` clauses.
- Never index low-cardinality columns alone (e.g. a boolean column like `IsActive` where 50% is true and 50% is false—the engine will just table scan anyway).
