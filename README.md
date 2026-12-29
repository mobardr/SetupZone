# SetupZone

SetupZone is a local online store for computer peripherals and desk equipment. It uses ASP.NET Core MVC to serve a SQL Server catalog, manage customer accounts and orders, and connect a shopping assistant to current product data.

**All payments and refunds are simulated.** Checkout lets a customer approve or decline a payment for demonstration purposes. The application does not collect card details or transfer money.

## Main features

- Browse as a guest, search by name, category or keyword, and view specifications, stock, discounts and customer reviews.
- Filter by category, price range, availability and sale status. Sort by price or popularity based on units sold.
- Start with 25 sample products across six categories. Prices are displayed in Israeli new shekels (ILS).
- Review current prices before paying. The server checks discounts and stock again at confirmation. A unique checkout ID prevents duplicate orders, and a database transaction keeps order creation and stock updates together.

### Customers

- Register and sign in automatically. The home page shows the customer's name, **My Profile**, **My Orders** and **Logout**. Registration does not require email verification.
- Edit profile details, change email or password, and optionally save a phone number and address. Checkout works without delivery details.
- Manage a persistent cart or use **Buy Now** for a single product without changing the cart.
- View personal order history and receipts. Cancel pending or processing orders to restore stock and record a simulated refund.
- Rate and review products after delivery.

### Administrators

- Manage categories, products, images, visibility, prices and inventory. Removing a product preserves previous order details.
- Schedule discounts for up to seven days.
- View customers and their order history, update fulfillment status, and track sales and cancellations.
- Hide or republish customer reviews. The server checks administrator permissions on protected actions.

### AI shopping assistant

Guests and customers can ask questions in English, Arabic or Hebrew. The assistant can recommend up to three available products, compare two items, and answer questions about prices, stock and specifications. It reports missing specifications and empty results.

The browser sends JSON to `POST /Assistant/Ask`. The server selects catalog candidates, sends the question and relevant product data to the configured provider, and validates returned product IDs against the database. The browser receives verified product details. If the provider is unavailable, the chat shows an error and shopping remains available.

Customers can revisit conversations, request suggestions based on previous purchases, and confirm or decline proposed cart additions. Avoid entering personal information in chat, as questions may be sent to the external provider.

## Technology stack

| Layer | Technology |
| --- | --- |
| Web application | C#, .NET 10, ASP.NET Core MVC, Razor views |
| Interface | Bootstrap, CSS, JavaScript and Fetch |
| Authentication | ASP.NET Core Identity, role-based authorization and HTTPS session cookies |
| Data | Entity Framework Core 10, SQL Server Express and EF Core migrations |
| Integrations | Groq via server-side HTTP requests, SkiaSharp for image processing |

## Installation and setup

The following steps use Windows, PowerShell, the .NET 10 SDK and SQL Server Express with Windows authentication. Install Git to clone the repository or extract a downloaded copy. Run the commands from the repository root in the same PowerShell session.

### 1. Restore dependencies

```powershell
$project = '.\src\SetupZone\SetupZone.csproj'
dotnet --list-sdks
Get-Service -Name 'MSSQL$SQLEXPRESS'
dotnet dev-certs https --trust
dotnet tool restore
dotnet restore $project
```

Check that the SQL Server instance is running. The local tool manifest supplies `dotnet-ef`.

### 2. Configure the database

Create the local development settings file once. This command preserves any existing configuration.

```powershell
$settings = '.\src\SetupZone\appsettings.Development.json'
if (-not (Test-Path -LiteralPath $settings)) {
    Copy-Item -LiteralPath '.\.config\appsettings.Development.example.json' -Destination $settings
}
$env:ASPNETCORE_ENVIRONMENT = 'Development'
```

The example uses `ConnectionStrings:ShopDb` with the local instance `localhost\SQLEXPRESS`, database `SetupZoneDb` and the current Windows account. It trusts the local SQL Server certificate for development. If you use another instance, edit the local copy before applying migrations. In JSON, write the instance separator as `\\`.

```powershell
dotnet build $project -c Debug
dotnet ef database update --project $project
```

The database account needs permission to create the database or update its schema. EF Core applies the existing migrations. On development startup, SetupZone imports missing SKUs from `data/products.json` and preserves edits to existing products, including hidden and removed items.

### 3. Configure Groq and the development administrator

The project already has a .NET User Secrets ID. The following PowerShell helper prompts for each value without putting it in command history. User Secrets are stored outside the repository in a local, unencrypted development file.

```powershell
function Set-SetupZoneSecret {
    param([string]$Name)
    $value = Read-Host $Name -AsSecureString
    try {
        if ($value.Length -eq 0) { throw 'Enter a nonempty value.' }
        $settingsMap = @{}
        $settingsMap[$Name] = [System.Net.NetworkCredential]::new('', $value).Password
        $settingsMap | ConvertTo-Json -Compress | dotnet user-secrets set --project $project
        if ($LASTEXITCODE -ne 0) { throw 'Could not save the setting.' }
    } finally {
        $value.Dispose()
        $settingsMap = $null
    }
}
```

For live assistant requests, obtain an API key from your Groq account and run the following command. The default provider is `Groq` and the configured model is `openai/gpt-oss-20b`. You can skip this step to run the store without live recommendations.

```powershell
Set-SetupZoneSecret 'Groq:ApiKey'
```

To create a development administrator, use an unused email address and a unique password containing uppercase and lowercase letters, a digit and a symbol. Use at least eight characters. Skip these commands if the account is already configured.

```powershell
Set-SetupZoneSecret 'DevelopmentAdmin:Email'
Set-SetupZoneSecret 'DevelopmentAdmin:Password'
```

The development initializer creates the administrator on startup. It leaves existing accounts, roles and passwords unchanged. Public registration always creates a customer. Keep credentials out of source files, browser scripts and shared logs.

## Run the store

```powershell
dotnet run --project .\src\SetupZone\SetupZone.csproj --launch-profile https
```

Open [Home](https://localhost:7000/), [Shop](https://localhost:7000/Products), [Register](https://localhost:7000/Account/Register) or the [Admin dashboard](https://localhost:7000/Admin). Use a separate browser session to test both roles. Stop the application with **Ctrl+C** before rebuilding. Restart it after changing local settings.

## Testing

Start the development application once to seed the catalog, then stop it. Run the following checks from the repository root.

```powershell
dotnet build $project -c Debug
dotnet build $project -c Release
dotnet run --file tests/AccountChecks.cs --no-launch-profile
dotnet run --file tests/AssistantChecks.cs --no-launch-profile
```

- **Account and checkout checks** start a separate HTTPS server using the Debug build. They cover registration, immediate sign-in, role isolation, profile updates, both checkout paths, payment failure, duplicate confirmations, stock contention, cancellation and reviews. The test requires permission to create and remove its own temporary database on `localhost\SQLEXPRESS`.
- **Assistant checks** use controlled provider responses and read the default local `SetupZoneDb` catalog. They require the expected sample products, prices and stock. They do not use a live API key.
- **Database checks** use the optional `sqlcmd` utility to verify catalog, cart, order, refund and review constraints. The script is read-only and assumes a populated sample catalog.

```powershell
sqlcmd -S 'localhost\SQLEXPRESS' -d SetupZoneDb -E -C -b -i tests/DatabaseChecks.sql
```

For a manual checkout test, register a customer, add a product to the cart and select **Decline payment**. Confirm that the cart and stock remain unchanged. Retry with **Approve payment** and verify that exactly one new order appears in **My Orders**.

## Academic disclaimer

SetupZone was developed for an Introduction to Computer Communications course. It demonstrates browser-to-server requests, HTTPS, authentication, relational transactions and external API calls in a local teaching environment. It is intended for academic use with sample data. It does not process real purchases or arrange deliveries.
