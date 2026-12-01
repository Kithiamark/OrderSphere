# 07. CI/CD Pipelines & Zero-Downtime Deployment

> **The Donkey & Soup Analogy**:
> Imagine a car factory assembly line.
> - **Without a CI/CD Pipeline (Manual Testing)**:
>   A worker builds a car. Before shipping it, they have to manually check every screw, test the brakes, check the oil, and test-drive it on the highway. If they are tired, they skip the brake check. A customer buys the car and crashes into a wall.
> - **With a CI/CD Pipeline (The Robotic Gate)**:
>   Every time a worker tightens a bolt, a robotic laser scanning station activates automatically:
>   1. Scans engine alignment (**Build**).
>   2. Fires 30 automated safety tests on the electronics (**Unit & Integration Tests**).
>   3. If even **ONE** test fails, the assembly line freezes, red sirens flash, and the car cannot move to the showroom (**Deployment Blocked**).
>   4. If all tests pass, the car is loaded onto an automated delivery truck (**Docker Publish**).

---

## 1. What is CI/CD?

- **Continuous Integration (CI)**:
  Developers frequently merge their code into the `main` branch. Every push or pull request automatically triggers an isolated cloud runner (GitHub Actions) to compile the code and execute the test suite. If anything breaks, the team is notified within 60 seconds.
- **Continuous Deployment (CD)**:
  Once code passes the CI quality gate, the pipeline automatically packages the application into a Docker container and deploys it to staging or production servers without requiring human intervention.

---

## 2. Anatomy of Our GitHub Actions Workflow

Look at [.github/workflows/ci-cd.yml](file:///home/kithia/Documents/antigravity/goofy-bardeen/.github/workflows/ci-cd.yml):

```yaml
name: OrderSphere CI/CD Pipeline

# When does this pipeline run?
on:
  push:
    branches: [ "main" ]
  pull_request:
    branches: [ "main" ]

jobs:
  # =========================================================================
  # JOB 1: Continuous Integration (CI)
  # =========================================================================
  build-and-test:
    name: Build & Test (.NET 9)
    runs-on: ubuntu-latest # Runs on a clean virtual machine hosted by GitHub

    steps:
      # Step 1: Download our code from the Git repository
      - name: Checkout Code
        uses: actions/checkout@v4

      # Step 2: Install the exact .NET 9 SDK
      - name: Setup .NET 9 SDK
        uses: actions/setup-dotnet@v4
        with:
          dotnet-version: '9.0.x'

      # Step 3: Cache NuGet Packages
      # If packages didn't change, reuses cache from previous runs (10x faster!)
      - name: Cache NuGet Packages
        uses: actions/cache@v4
        with:
          path: ~/.nuget/packages
          key: ${{ runner.os }}-nuget-${{ hashFiles('**/*.csproj', 'OrderSphere.sln') }}
          restore-keys: |
            ${{ runner.os }}-nuget-

      # Step 4: Restore dependencies
      - name: Restore Dependencies
        env:
          DOTNET_SYSTEM_NET_DISABLEIPV6: 1
        run: dotnet restore OrderSphere.sln

      # Step 5: Compile solution in Release configuration
      - name: Build Solution
        run: dotnet build OrderSphere.sln --configuration Release --no-restore

      # Step 6: Run all Unit and Integration Tests!
      - name: Run Unit & Integration Tests
        run: dotnet test OrderSphere.sln --configuration Release --no-build --verbosity normal --logger "trx;LogFileName=test_results.trx"

      # Step 7: Upload test results report artifact
      - name: Publish Test Results
        uses: actions/upload-artifact@v4
        if: always() # Upload report even if tests failed so developers can inspect the errors!
        with:
          name: test-results
          path: '**/TestResults/*.trx'

  # =========================================================================
  # JOB 2: Continuous Deployment (CD)
  # Only executes IF:
  # 1. Job 1 passed with 0 test failures ('needs: build-and-test')
  # 2. The branch being pushed is 'main' ('github.ref == refs/heads/main')
  # =========================================================================
  containerize:
    name: Docker Build & Verification
    needs: build-and-test
    runs-on: ubuntu-latest
    if: github.ref == 'refs/heads/main'

    steps:
      - name: Checkout Code
        uses: actions/checkout@v4

      - name: Set up Docker Buildx
        uses: docker/setup-buildx-action@v3

      # Build the production Docker image and tag it with the unique git commit hash!
      - name: Build Docker Image
        uses: docker/build-push-action@v5
        with:
          context: .
          file: ./Dockerfile
          push: false # Set to true when pushing to Docker Hub or AWS ECR
          tags: ordersphere-api:${{ github.sha }},ordersphere-api:latest
          cache-from: type=gha
          cache-to: type=gha,mode=max
```

---

## 3. Zero-Downtime Rolling Deployment with Health Checks

When deploying a new version of your API to production, you cannot simply stop the old version.
If you kill the old process while the new container boots, compiles views, and runs EF Core database migrations, users visiting your site for those 30 seconds will see:
`HTTP 502 Bad Gateway` or `HTTP 504 Gateway Timeout`.

### The Solution: Health Probes (`/health`)

In [Program.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/src/OrderSphere.Api/Program.cs), we registered ASP.NET Core Health Checks:
```csharp
builder.Services.AddHealthChecks();
...
app.MapHealthChecks("/health");
```

### How Cloud Orchestrators (Kubernetes / AWS ALB / Docker Swarm) Use It:

```mermaid
sequenceDiagram
    autonumber
    actor User as Customers
    participant LB as Load Balancer
    participant V1 as Old Container (V1)
    participant V2 as New Container (V2)

    User->>LB: Normal HTTP Requests
    LB->>V1: Route traffic to V1
    Note over V2: CI/CD launches V2 container in background
    LB->>V2: Poll GET /health
    V2-->>LB: 503 Service Unavailable (Applying migrations...)
    LB->>V1: Continue routing all customer traffic to V1!
    Note over V2: Migrations done, app warm
    LB->>V2: Poll GET /health
    V2-->>LB: 200 OK "Healthy"
    Note over LB: Load balancer switches traffic to V2!
    LB->>V2: Route new customer traffic to V2
    LB->>V1: Gracefully drain in-flight requests & stop V1
```

- **Result:** The user never experiences an error, a dropped connection, or a second of downtime during deployments!
- We wrote a real end-to-end test verifying `/health` responds with `200 OK "Healthy"` in [HealthCheckTests.cs](file:///home/kithia/Documents/antigravity/goofy-bardeen/tests/OrderSphere.IntegrationTests/HealthCheckTests.cs).
