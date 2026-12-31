# FreeMarket – Defense Study Guide

This guide explains the whole project so that two students can defend it. Student A owns Part 1. Student B owns Part 2. Both must know Part 0 and Part 3.

How to read a reference: `Services/CheckoutService.cs:115` means file `Services/CheckoutService.cs`, line 115, inside the `AiShop` folder. Views and CSS are given by file name only. If someone edits a file later, the line numbers after the edit move, so search for the method name.

## Part 0 – What both of you must know

### 0.1 The project in 60 seconds

FreeMarket is an online electronics shop. It is an ASP.NET Core 8 MVC application written in C#. It runs on localhost. The data is stored in SQL Server Express and is read and written with Entity Framework Core 8 (EF Core). The pages use Bootstrap, plain JavaScript (`fetch` with JSON) and WebGL for the products you can turn by hand.

There are three kinds of visitors:

- **Guest** (not logged in): can browse, search, use the cart and talk to the AI assistant.
- **Customer**: can also pay, see their own orders and cancel an order.
- **Admin**: manages products, categories, discounts, stock, orders and customers. An admin cannot buy.

Three things are special and you will be asked about them:

- **Checkout is safe.** Prices are recalculated on the server. Stock is reduced with one conditional SQL UPDATE inside a transaction. A unique checkout id stops duplicate orders.
- **Payment is a sandbox.** The customer pays with a test card or with PayPal. No real money moves, a real card number is refused, and no card data is stored.
- **The AI assistant ("Nova")** works through our server only. The browser never talks to the AI company. The API key stays on the server. Every product the AI suggests is checked against the database.

### 0.2 The MVC request lifecycle in this project

MVC means Model–View–Controller. The **Controller** receives the request. The **Model** is the data (entities and ViewModels). The **View** is the Razor page that becomes HTML. This project adds a **Service** layer between controllers and the database, so the business rules are in one place.

Every request passes through the middleware pipeline first. Middleware is a chain of small components. Each one looks at the request and passes it on. The order is in `Program.cs:124-147`:

1. Error handler and HSTS, only outside Development (`Program.cs:124-128`).
2. Friendly status pages for 400/403/404 (`Program.cs:129`).
3. A fixed culture so prices show as ₪1,290.00 (`Program.cs:131-137`).
4. HTTPS redirection (`Program.cs:138`).
5. Static files from `wwwroot` (`Program.cs:139`).
6. Routing (`Program.cs:140`).
7. Session (`Program.cs:141`).
8. Authentication, then authorization (`Program.cs:142-143`).
9. The default route `{controller=Home}/{action=Index}/{id?}` (`Program.cs:145-147`).

**Traced example 1 (HTML page):** the user opens `https://localhost:7243/Products?q=samsung&sort=price_asc`.

1. The browser sends an HTTP GET request.
2. The pipeline runs. Routing reads the URL: controller `Products`, action `Index`.
3. Model binding copies the query string into a `ProductFilter` object (`ViewModels/ProductViewModels.cs:30`).
4. `ProductsController.Index` runs (`Controllers/ProductsController.cs:25`). It checks the filter values (lines 29-40).
5. It calls the service: `CatalogService.ListAsync` (`Services/CatalogService.cs:55`), which gets the products from `SearchAsync` (line 79).
6. `SearchAsync` builds one LINQ query. EF Core translates it to one SQL SELECT. The search words become `LIKE` conditions (lines 86-91). The effective price and the popularity are computed by SQL (lines 30-52). The sort is applied (lines 101-108).
7. The service returns a `ProductListViewModel` and the controller returns `View(vm)` (`Controllers/ProductsController.cs:42-44`).
8. Razor renders `Views/Products/Index.cshtml` inside `Views/Shared/_Layout.cshtml`. The list is the partial view `Views/Shared/_ProductList.cshtml`, and each product in it is drawn by `Views/Shared/_ProductCard.cshtml`.
9. The server answers with status 200 and HTML.

**Traced example 2 (JSON):** the user clicks "Add to Cart" on a product card.

1. `wwwroot/js/site.js:132-140` stops the normal form post and calls `FreeMarket.addToCart`.
2. `wwwroot/js/site.js:69-70` sends `POST /Cart/AddJson` with the JSON body `{"productId": 5, "quantity": 1}`. The anti-forgery token goes in a header (`wwwroot/js/site.js:19`).
3. `CartController.AddJson` runs (`Controllers/CartController.cs:31`). It calls `CartService.AddAsync` (`Services/CartService.cs:89`).
4. The service checks the product and the stock in the database, then saves the line.
5. The controller answers 200 with `{"ok": true, "message": "...", "count": 3}`, or 400 with `{"ok": false, "message": "..."}` (`Controllers/CartController.cs:36-37`).
6. `wwwroot/js/site.js:71-77` lets the product picture fly into the cart, updates the number on the cart and shows a small message.

### 0.3 Folder map

| Folder or file | What it is for |
|---|---|
| `Program.cs` | Start-up: services, cookies, session, AI client, middleware order, default route |
| `Models/` | EF Core entities = database tables (Role, User, Category, Product, Cart, CartItem, Order, OrderItem, Review) |
| `Data/` | `ShopDbContext` (table rules), `DbSeeder` (creates and fills the database), `seed-products.json` (the product data) |
| `ViewModels/` | Classes shaped for one form or one page. They carry the validation attributes |
| `Services/` | Business rules: `Pricing`, `CatalogService`, `ProductImages`, `CartService`, `CheckoutService`, `PaymentSimulator` (test cards), `IPayPalGateway` with `PayPalSandboxGateway` and `PayPalDemoGateway`, `PayPalOptions`, `AiAssistantService`, `AiOptions`, `ReviewService` (topic 1.9), `RecommendationService` (topic 2.11), `EmailSender`, `ShopEmails` and `SmtpOptions` (topic 2.10), `CurrentUser` |
| `Controllers/` | One class per area: Home, Products, Reviews, Cart, Checkout, Orders, Account, Chat, Admin, AdminProducts, AdminCategories, AdminOrders, AdminCustomers |
| `Views/` | Razor pages and shared partials (`_Layout`, `_Logo`, `_CategoryStrip`, `_ProductList`, `_ProductCard`, `_ProductPicture`, `_Price`, `_ChatWidget`, `_Alerts`, `_Stars`, and the four `_Order...` parts), plus `_PhoneScene` (the iPhone card on the home page) and `_AccountPanel` (login and register) |
| `wwwroot/js/` | `site.js` (shared helpers, light or dark look), `cart.js`, `chat.js`, `checkout.js`, `account.js` (login and register), `ribbon.js` (the ribbon of light), `motion.js` (3D view, flying picture, payment card), `pages.js` (the saved look, and the picture that grows into its page) |
| `wwwroot/3d/` | The live 3D products: `viewer.js`, `shader.js`, `shapes.js`, `models.js`, `screens.js` (topic 1.8) |
| `wwwroot/css/`, `wwwroot/images/`, `wwwroot/uploads/` | Styles, product pictures (the makers' photos in `images/photos/`, our own illustrations of the older products in `images/products/`), images uploaded by the admin |
| `appsettings.json` | Connection string, AI, PayPal and mail settings (no secrets inside) |
| `App_Data/outbox/` | Emails that were saved and not sent (topic 2.10). Delete `App_Data` before you hand the project in: the emails contain customer details |
| `Properties/launchSettings.json` | The ports: HTTPS 7243 and HTTP 5243 |

A **ViewModel** is a class made for one screen. It is not a table. Example: `CheckoutViewModel` has card fields, but the `Order` table has no card columns.

**Dependency injection** means that ASP.NET Core creates the services and gives them to the controllers through the constructor. The services are registered in `Program.cs:68-109`.

### 0.4 How to run it and reset the database

1. You need the .NET 8 SDK and SQL Server Express (instance `localhost\SQLEXPRESS`). The connection string is in `appsettings.json:3`.
2. Trust the development HTTPS certificate once: `dotnet dev-certs https --trust`.
3. (For the AI) store an API key with user-secrets. See topic 2.8.
4. Run with F5 in Visual Studio, or `dotnet run --launch-profile https` from the `AiShop` folder. Open `https://localhost:7243`.
5. On the first start the database `FreeMarketDb` is created and filled automatically (`Program.cs:116-121`, `Data/DbSeeder.cs:20`).

**Reset the database:** stop the site, delete the database `FreeMarketDb` (in SSMS, or `DROP DATABASE FreeMarketDb`), and run again. The demo data is written only when the Roles table is empty (`Data/DbSeeder.cs:59-64`).

**Demo accounts:** one admin and four customers are seeded. The e-mails and passwords are in `README.md`, section "Demo accounts". They are not printed here.

**Test cards.** The shop accepts exactly seven card numbers, the well-known ones that payment companies publish for testing (`Services/PaymentSimulator.cs:24-33`). The checkout page has a button for each one that fills in the form.

| Card number | Brand | Result |
|---|---|---|
| `4242 4242 4242 4242` | Visa | Approved |
| `5555 5555 5555 4444` | Mastercard | Approved |
| `3782 822463 10005` | American Express | Approved |
| `4000 0000 0000 0002` | Visa | Declined by the card issuer |
| `4000 0000 0000 9995` | Visa | Insufficient funds |
| `4000 0000 0000 0127` | Visa | Wrong security code |
| `4000 0000 0000 0119` | Visa | Processing error |

Any other number is refused, also a real one. The expiry must be MM/YY and not in the past, for example 12/29. The security code is any 3 digits, or 4 digits for American Express.

**PayPal** needs no set-up for the demo: without keys the button opens a demo wallet inside our own site. With keys the shop uses PayPal's real sandbox (topic 1.7).

**The pages need no internet.** Bootstrap, the icons, the fonts and the jQuery validation scripts are files inside the project, in the folder `wwwroot/lib` (versions and licences: `wwwroot/lib/README.md`; the licences of the two fonts, Bricolage Grotesque for headings and Hanken Grotesk for text, are next to them in `wwwroot/lib/fonts`). They are linked in `Views/Shared/_Layout.cshtml` and `Views/Shared/_ValidationScriptsPartial.cshtml`. The 3D view and the ribbon are our own code and also local. Only the AI assistant, PayPal when its keys are set, and email when a mail account is set, call the internet. All these calls are made by the server.

### 0.5 Validation: client and server

Validation happens twice on purpose. The client check is for comfort (fast feedback). The server check is for safety (the browser can be bypassed).

| Layer | How | Where |
|---|---|---|
| Client | Data Annotations become `data-val-*` attributes; jQuery Unobtrusive Validation reads them | `Views/Shared/_ValidationScriptsPartial.cshtml`, used by the Login, Register, Checkout, product, discount and category forms |
| Client | Small JavaScript checks (quantity at least 1, card formatting) | `wwwroot/js/cart.js:54-58`, `wwwroot/js/checkout.js:26-45` |
| Server | `ModelState.IsValid` after model binding, using the same Data Annotations | every POST action, for example `Controllers/AccountController.cs:80` |
| Server | Extra rules in code (`IValidatableObject`, Luhn, stock, unique names) | `ViewModels/AdminViewModels.cs:56-62` and `84-95`, `Controllers/CheckoutController.cs:291-301` |
| Database | CHECK constraints and unique indexes, the last line of defence | `Data/ShopDbContext.cs:54-60`, `75`, `81`, `109-112` |

### 0.6 Requirement → where it is met

| Spec requirement | How it is met | Main reference |
|---|---|---|
| MVC + C# on localhost | ASP.NET Core 8 MVC, default route | `Program.cs:19-20`, `Program.cs:145-147` |
| Relational DB via EF Core | SQL Server Express, `ShopDbContext`, 9 tables | `Program.cs:25-27`, `Data/ShopDbContext.cs:10-18` |
| Admin and Customer roles | `Roles` table, role claim in the cookie, `[Authorize(Roles=...)]` | `Models/Role.cs:6-7`, `Controllers/AdminController.cs:12`, `Controllers/CheckoutController.cs:17` |
| 25+ realistic products, 4+ categories, in the DB | 28 products in 7 categories are on show in the gallery. 46 are stored in the DB; the other 18 are hidden and the admin can show each of them with one click | `Data/seed-products.json`, `Data/DbSeeder.cs:88-95` |
| Search, filter, sort, popularity | One SQL query built in `SearchAsync` | `Services/CatalogService.cs:79-120` |
| Cart | Session cart for guests, DB cart for customers | `Services/CartService.cs:34-43` |
| Buy Now | Checkout of one product without touching the cart | `Controllers/CheckoutController.cs:53-73` |
| Simulated payment, predictable result | Seven test cards with a fixed result each; PayPal sandbox or demo wallet | `Services/PaymentSimulator.cs:22-47`, `Controllers/CheckoutController.cs:145-198` |
| Atomic stock update | Conditional UPDATE in a transaction | `Services/CheckoutService.cs:108-125` |
| Idempotent unique checkout id | `Guid` per checkout + unique index | `Controllers/CheckoutController.cs:277`, `Data/ShopDbContext.cs:81` |
| AI assistant through the MVC server | Browser → `ChatController` → `AiAssistantService` → AI API | `Controllers/ChatController.cs:43`, `Services/AiAssistantService.cs:67` |
| AI product ids validated, max 3, in stock, DB values | Validation block in `Ask` | `Controllers/ChatController.cs:71-147` |
| AI failure reported, shop keeps working | `AiUnavailableException` → 502/503/504 JSON | `Controllers/ChatController.cs:64-69`, `Services/AiOptions.cs:35-50` |
| API key server-side | Read from configuration / user-secrets, sent only by the server | `Services/AiAssistantService.cs:189-190`, `Program.cs:102` |
| HTTPS | Redirection, secure cookies, `[RequireHttps]` on checkout | `Program.cs:138`, `Program.cs:38`, `Controllers/CheckoutController.cs:18` |
| Cookies and sessions | Auth cookie + session cookie | `Program.cs:30-52`, `Program.cs:56-64` |
| JSON | Cart and chat endpoints | `Controllers/CartController.cs:31-64`, `Controllers/ChatController.cs:41-155` |
| Correct HTTP status codes | 200, 204, 302, 400, 403, 404, 502, 503, 504 | topic 2.9 |
| Meaningful error messages | Text for every failure case, shown by `_Alerts` or as JSON | `Services/CartService.cs:91-104`, `Services/CheckoutService.cs:71-73` |
| Validation, client and server | Data Annotations + jQuery validation + server checks | topic 0.5 |
| Email notifications (bonus) | Background queue, SMTP with TLS, or a saved file without an account | `Services/EmailSender.cs:40-62`, `Services/ShopEmails.cs:29-51` |
| Reviews by purchasers (bonus) | Only after a paid order; one per customer and product | `Services/ReviewService.cs:15-62`, `Controllers/ReviewsController.cs:22-47` |
| Personal recommendations (bonus) | "Picked for you" on the home page, and purchase names for the assistant | `Services/RecommendationService.cs:28-66`, `Controllers/ChatController.cs:55-56` |
| Card numbers never stored | No card column in any table; card lives only in the request | `Models/Order.cs:12-41`, `ViewModels/CheckoutViewModels.cs:45-63` |

**The 8 optional features.** All of them are built.

- **Six work as soon as the shop runs** (the assistant itself needs its AI key): the chat remembers the conversation, adding to the cart from the chat after a confirmation, answers in several languages, cancelling an order with the stock restored, personal recommendations, and reviews by purchasers.
- **Email notifications** are written and saved without any set-up. With a Gmail app password in user-secrets they reach a real mailbox. A test email sent on 31 December 2026 arrived.
- **The external payment sandbox** needs PayPal keys and the lecturer's approval. Without keys the built-in demo wallet runs, and that is not an external sandbox.

## Part 1 – Student A: data, catalog, cart, checkout

### 1.1 Database and models

**What it does**

The database has 9 tables. Each table is a C# class in `Models/`. `ShopDbContext` tells EF Core the rules: sizes, relations, unique indexes and CHECK constraints. At start-up `DbSeeder` creates the database if it is missing and fills it with demo data.

**How it works**

1. `Program.cs:25-27` reads the connection string and registers `ShopDbContext`.
2. At start-up `Program.cs:116-121` calls `DbSeeder.SeedAsync`.
3. `Data/DbSeeder.cs:20` calls `EnsureCreatedAsync`. If the database does not exist, EF Core creates it with all tables from the model. If it exists, nothing happens.
4. If a role already exists, the demo data is not written again (`Data/DbSeeder.cs:59-64`). Only the product list is brought up to date, once (step 8).
5. It inserts 2 roles (`Data/DbSeeder.cs:69-71`) and 5 users with hashed passwords (`Data/DbSeeder.cs:73-86`).
6. It reads the file `seed-products.json` (`Data/DbSeeder.cs:57-58`) and inserts 7 categories and 46 products (`Data/DbSeeder.cs:88-95`). 28 products are visible and 18 are hidden.
7. Three products get a discount from the same file (`Data/DbSeeder.cs:168-171`). 8 past orders are added (`Data/DbSeeder.cs:99-126`), so the admin pages have a history. They are orders of the older products; some of those are hidden now. Then 7 demo reviews are added, only for products that the demo customers have in those orders (`Data/DbSeeder.cs:132-152`).
8. A database made with the older catalog is updated once by `UpdateCatalogAsync` (`Data/DbSeeder.cs:179-194`): the 12 new products and the missing category are added, and 18 of the 34 older products are hidden. It all happens in one transaction. Products that an admin added are left alone. A database that already has the new products is not changed again.

**46 products stored, 28 on show.** 12 of the visible products have the maker's own picture. The other 16 have an illustration made for this project, and the page says so under the picture. The 18 hidden products are complete too (price, stock, description, specifications). They are hidden, not deleted, because past orders point to some of them. Admin → Products lists all 46. Manage → "Show in catalog" puts one back in the shop at once.

| Entity | File | Important points |
|---|---|---|
| Role | `Models/Role.cs:4` | "Admin" or "Customer"; name is unique |
| User | `Models/User.cs:5` | Unique e-mail; `PasswordHash`; one role |
| Category | `Models/Category.cs:5` | Unique name |
| Product | `Models/Product.cs:3` | Price, stock, specifications, `IsHidden`, `IsDeleted`, optional discount |
| Cart, CartItem | `Models/Cart.cs:4`, `Models/Cart.cs:13` | One cart per user; one line per product |
| Order | `Models/Order.cs:12` | `CheckoutId` (unique), status, total, shipping, `PaymentMethod` ("Card" or "PayPal") and `PaymentReference` (the transaction id); no card data |
| OrderItem | `Models/Order.cs:43` | Snapshot of name and prices at purchase time |
| Review | `Models/Review.cs` | 1 to 5 stars and an optional text; one per customer and product |

Terms:

- A **foreign key** links a row to a row in another table (for example `Product.CategoryId`).
- A **unique index** makes the database refuse a second row with the same value.
- A **CHECK constraint** is a rule the database enforces on every row.
- **Restrict** means "you cannot delete the parent while children exist". **Cascade** means "delete the children too".

The rules in `Data/ShopDbContext.cs`:

- Unique indexes: role name (line 25), e-mail (30), category name (37), name of an active product (51, a filtered index: only rows with `IsDeleted = 0`), one cart per user (65), one line per product per cart (72), one order per checkout id (81), one review per customer and product (109).
- CHECK constraints: stock ≥ 0 (56), price > 0 (57), discount empty or 1–90 (58-59), cart quantity > 0 (75), stars 1–5 (112).
- Restrict: user→role (31-32), product→category (47-48), order→user (89-90), order item→product (99-100).
- Cascade: cart→user (66-67), cart item→product (73-74), order item→order (101-102), review→product and review→user (110-111).
- Money columns are `decimal(10,2)` (46, 82, 96, 97). The order status is stored as text (83).

**Why `EnsureCreated` and not migrations.** A migration is a versioned script that changes an existing database step by step. `EnsureCreated` just creates everything once. We chose it because the examiner can press F5 and get a ready database with no commands. The cost: it never upgrades a database that already exists. Three later additions, the product-name index, the two payment columns and the `Reviews` table, are therefore added by hand-written SQL at start-up (`Data/DbSeeder.cs:29-55`). The new product list of an older database is also written by code at start-up (`Data/DbSeeder.cs:179-194`). Any other model change means deleting and recreating the database. There is no `Migrations` folder in the project. A real shop would use migrations.

**Where it is**

- `Data/ShopDbContext.cs:20-114` (all rules)
- `Data/DbSeeder.cs:16-152` (create and seed), `154-173` (one product and its discount), `179-194` (update of an older catalog)
- `Data/seed-products.json` (categories and products)
- `Models/*.cs`
- `appsettings.json:3` (connection string)

**Requirement it satisfies**

Relational database through EF Core; at least 25 realistic products in at least 4 categories stored in the database (28 products in 7 categories are on show in the gallery; 46 are stored); roles stored in the database.

**Questions you may be asked**

- **Q: Where are the products defined? Are they hardcoded in views?** A: No. They are in `seed-products.json`. The seeder copies them into the `Products` table. All pages read the database. One part of the home page is made for one product: the iPhone card has its own picture and title. Its prices and links come from the database, and without both iPhones in the shop the card is left out.
- **Q: The assignment asks for 25 products. How many do you have?** A: 28 on show, in 7 categories. The home page shows the number, and it is counted in the database. The database stores 46; the other 18 are hidden. Open Admin → Products to see all of them, and show any hidden one with Manage → "Show in catalog". The number on the home page goes up at once.
- **Q: Why does `OrderItem` copy the product name and price?** A: It is a snapshot. If the admin later changes the price or removes the product, old orders stay correct (`Models/Order.cs:52-55`).
- **Q: What stops a negative stock?** A: Three layers: the form validation, the conditional UPDATE at checkout, and the CHECK constraint `CK_Product_Stock_NonNegative`.
- **Q: Why can a product not be really deleted?** A: `OrderItem → Product` is Restrict. The database refuses the delete while orders point to it. So we use a soft delete (`IsDeleted`).
- **Q: Why no migrations?** A: See above. Simple set-up for a demo; not suitable for production.
- **Q: Is the product name unique in the database?** A: Yes, among active products. The controller checks it first to give a friendly message (`Controllers/AdminProductsController.cs:277`), and a filtered unique index repeats the rule (`Data/ShopDbContext.cs:51`). A removed product keeps its name without blocking a new product with that name. A database made before this index existed gets it at start-up (`Data/DbSeeder.cs:29-40`).

**Show it live**

Open SQL Server Object Explorer (or SSMS), expand `FreeMarketDb` → Tables. Open `Users` and show that `PasswordHash` is unreadable. Open `Orders` and show `PaymentMethod` and `PaymentReference`, and that there is no card column.

### 1.2 Catalog: search, filters, sorting, prices

**What it does**

The catalog page lists visible products. The user can search by words, filter by category, price range, "in stock" and "on sale", and sort by price, popularity or newest. Hidden and removed products never appear. A category without a visible product does not appear either. The discounted price is computed in one place.

**How it works**

1. `GET /Products` reaches `ProductsController.Index` (`Controllers/ProductsController.cs:25`). The query string is bound to `ProductFilter` (`ViewModels/ProductViewModels.cs:30-55`).
2. Bad filter values are reported and ignored, the good ones still apply (`Controllers/ProductsController.cs:29-40`). Example: min price greater than max price.
3. `CatalogService.SearchAsync` starts from `Visible()`: not hidden and not deleted (`Services/CatalogService.cs:22`, `81`).
4. Search: the text is split into up to 6 words. Every word must appear in the name, the category name, the description or the specifications (lines 83-92). In SQL this is `LIKE '%word%'`.
5. Category and in-stock filters are added (lines 93-94).
6. `Cards()` projects each product to a `ProductCardViewModel` inside SQL (lines 30-52). It computes `DiscountActive`, `EffectivePrice` and `UnitsSold`.
7. On-sale and price filters use the effective price (lines 97-99).
8. Sorting (lines 101-108): `price_asc`, `price_desc`, `popular`, `newest`, otherwise "Featured".
9. One SQL query runs at `ToListAsync` (line 109).
10. "Featured" gets one more step in C# (lines 112-119): products in stock first, then products with a real photo, and the categories take turns by best seller. This step is not in SQL, because which products have a photo is known from the files and not from a column.
11. The home page uses the same list without a filter (`Controllers/HomeController.cs:22-30`). The filter and sort buttons, the small "chips" that remove one filter and the category strip are normal links and one GET form, so every choice is visible in the address.

**Popularity** = the number of units sold in orders whose payment status is "Paid" (`Services/CatalogService.cs:50`). A cancelled order becomes "Refunded", so it stops counting.

**Price rule** (`Services/Pricing.cs:10-18`): a discount is active when the percent is set and now is between start and end. Effective price = price × (100 − percent) / 100, rounded to 2 decimals. The same class is used by the cart, the checkout and the AI, so all of them agree.

**Hidden vs soft-deleted:**

- **Hidden** (`IsHidden`): the admin temporarily hides the product. It stays in the admin list, and one click shows it again.
- **Soft delete** (`IsDeleted`): the product is "removed" but the row stays, so old orders still link to it. It is also removed from open carts.
- Both give 404 on the details page (`Controllers/ProductsController.cs:51-52`).

**Where it is**

- `Controllers/ProductsController.cs:25-45` (Index), `49-65` (Details)
- `Services/CatalogService.cs:22`, `30-52`, `55-77`, `79-120`
- `Services/Pricing.cs:8-18`
- `Controllers/HomeController.cs:22-30` (home page: the banner, the categories, the iPhone card and every product)
- `Services/ProductImages.cs:41-56` (finds the picture of a product: the maker's photo, or the illustration, and whose photo it is)
- `Views/Home/Index.cshtml`, `Views/Home/_PhoneScene.cshtml`, `Views/Products/Index.cshtml`, `Views/Products/Details.cshtml`, `Views/Shared/_CategoryStrip.cshtml`, `Views/Shared/_ProductList.cshtml`, `Views/Shared/_ProductCard.cshtml`, `Views/Shared/_ProductPicture.cshtml`, `Views/Shared/_Price.cshtml`

**Requirement it satisfies**

Search, filter and sort including by popularity; catalog read from the database; hide/remove products.

**Questions you may be asked**

- **Q: Is filtering done in C# or in SQL?** A: In SQL. `SearchAsync` builds an `IQueryable`. Nothing is loaded until `ToListAsync`. Only the "Featured" order is finished in C#, after the query, because it depends on which products have a photo file.
- **Q: How is popularity calculated?** A: Sum of `Quantity` of order items in paid orders, per product, as a sub-query (`Services/CatalogService.cs:50`).
- **Q: I search "samsung oled". What happens?** A: Two words. Each must match somewhere (AND between words, OR between the four fields).
- **Q: Does the price filter use the original or the discounted price?** A: The discounted (effective) price (`Services/CatalogService.cs:98-99`).
- **Q: What does the home page count show?** A: `CountAsync` of visible products (`Controllers/HomeController.cs:26`). It changes when the admin adds, hides or removes a product.
- **Q: Is there paging?** A: No. With 28 visible products it is not needed. A big catalog would need it.
- **Q: Who decides which products come first?** A: The server. Products in stock come first, then products with a real photo, and the categories take turns by best seller (`Services/CatalogService.cs:112-119`). The deal in the banner is the biggest discount on a product in stock.
- **Q: What happens to a category when all its products are hidden?** A: It disappears from the menu, because an empty category is not shown (`Services/CatalogService.cs:25-27`). Show one of its products and it is back. Now all 7 categories have products on show.
- **Q: Are the product pictures photos?** A: For 12 of the 28 products on show, yes. They are the makers' own product pictures with the background cut away (for the watch glass, the picture of its seller). The rights stay with the companies: the footer and the page `/Home/PhotoCredits` say so and name them, and we use the pictures only in this student project. The other products, 16 on show and 18 hidden, have illustrations that were made for this project (`wwwroot/images/products/CREDITS.md`), and the site marks them "Illustration".
- **Q: How does the light and dark look work?** A: The page is light. Every colour in `wwwroot/css/site.css` is a variable with two values. The button at the top changes one attribute on the page, `data-bs-theme`, and saves the choice in the browser (`wwwroot/js/site.js:100-107`). `wwwroot/js/pages.js:7` reads it before the page is drawn, so there is no flash. Nothing is sent to the server.
- **Q: Who made the logo?** A: We did. It is a shopping bag with the ribbon of light running through it, written as SVG in `Views/Shared/_Logo.cshtml`. The bag takes the colour of the text, so one drawing works in both looks. The small icon in the browser tab is `wwwroot/favicon.svg`, the same mark with two strands.

**Show it live**

Type `oled` in the search field. Open Filter, choose Smartphones and max price 2000, then Sort → "Price: low to high": Galaxy A17 comes first, then Galaxy A37 with its old price crossed out. Then show Best sellers (at the bottom of every page). In a new database none of the visible products has been sold yet, so buy one as a customer and show that it moves to the top.

### 1.3 Cart

**What it does**

Anyone except an admin can fill a cart. A guest's cart lives in the session. A logged-in customer's cart lives in the database. When a guest logs in, the guest cart is merged into the database cart. Every change is checked against the current stock.

**How it works**

1. `CartService.GetRawAsync` returns pairs of product id and quantity. If a user id exists it reads `CartItems`; otherwise it reads the session (`Services/CartService.cs:34-43`).
2. The session cart is a JSON dictionary under the key `GuestCart` (lines 16, 227-236).
3. `AddAsync` (lines 89-108) refuses: an admin, a quantity below 1, a missing or hidden product, an out-of-stock product, more than the stock, more than 20 per line.
4. `SetQuantityAsync` (lines 111-128) applies the same checks when the quantity changes.
5. `SaveLineAsync` (lines 185-214) writes to the database or to the session. If two requests create the same cart line at the same moment, the unique index throws; the code reloads and retries once (lines 201-205).
6. `BuildViewModelAsync` (lines 54-84) prices the cart with the **current** database prices and marks problems ("Out of stock", "Only 2 unit(s) left").
7. On login, `MergeGuestCartAsync` (lines 153-181) adds guest quantities to the database cart, capped by stock and by 20. The session cart is removed first, so a repeated login cannot merge twice (line 171).

JSON endpoints used by JavaScript:

| Endpoint | Called from | Success | Failure |
|---|---|---|---|
| `POST /Cart/AddJson` | `wwwroot/js/site.js:70` | 200 `{ok, message, count}` | 400 `{ok:false, message}` |
| `POST /Cart/UpdateJson` | `wwwroot/js/cart.js:18` | 200 with new quantity and totals | 400 with the same fields and the server quantity |
| `GET /Cart/Count` | `wwwroot/js/site.js:82-93`, when the Back button restores an old copy of a page (`pageshow`, lines 117-121) | 200 `{count}` | – |

`cart.js` never calculates money itself. It shows what the server returns (`wwwroot/js/cart.js:37-42`). If the server says 400, it puts the server's quantity back in the box (line 32). Without JavaScript the normal form posts `Cart/Add`, `Cart/Update` and `Cart/Remove` still work (`Controllers/CartController.cs:18-27`, `67-83`).

**Where it is**

- `Services/CartService.cs:16-17` (constants), `34-84`, `89-128`, `153-181`, `185-236`
- `Controllers/CartController.cs:15-87`
- `ViewModels/CartViewModels.cs:3-35`
- `Controllers/AccountController.cs:53-56` and `105` (merge on login and on register)
- `wwwroot/js/cart.js:13-43`, `wwwroot/js/site.js:69-79`
- `Views/Cart/Index.cshtml`

**Requirement it satisfies**

Shopping cart; cookies and sessions; JSON; correct status codes (400 when the quantity is above stock).

**Questions you may be asked**

- **Q: Why is the guest cart in the session and not in the database?** A: A guest has no user row to attach it to. The session is simple and needs no clean-up job. The cost: it is in server memory, so it is lost when the server restarts or after 2 hours idle.
- **Q: Why is the customer cart in the database?** A: It survives logout, restart and another device.
- **Q: What if the price changes while the product is in my cart?** A: The cart stores only id and quantity. Prices are read again every time (`Services/CartService.cs:58`, `73-74`).
- **Q: Can I put 1000 units in the cart with a hand-made request?** A: No. The server limits a line to the stock and to 20 (`Services/CartService.cs:101-104`).
- **Q: What happens to a cart line when the product is hidden?** A: It stays but shows "This product is no longer available" and checkout is blocked. A soft delete removes it from carts (`Controllers/AdminProductsController.cs:173`).

**Show it live**

As a guest add two products. Open DevTools → Network. On the cart page press "+" until the stock is passed: the request `UpdateJson` returns 400 with a message. Then log in: the same items are still in the cart (merged).

### 1.4 Buy Now

**What it does**

"Buy Now" opens the checkout page for one product and a chosen quantity. It does not use or change the cart. Only a logged-in customer can do it.

**How it works**

1. The button sends `GET /Checkout/BuyNow?productId=5&quantity=1`.
2. The controller is `[Authorize(Roles = Role.Customer)]` (`Controllers/CheckoutController.cs:17`). A guest is redirected to login and comes back afterwards.
3. `BuyNow` (lines 53-73) loads the product. Hidden or removed → 404 (line 56).
4. Quantity must be 1–20 (lines 57-61) and not above stock (lines 62-68). Otherwise the user is redirected back with an error message.
5. A new checkout id is created and the mode is `buynow` (line 70).
6. The summary is built for this single line (line 71) and the normal checkout view is shown (line 72).
7. On confirm, the server uses the posted product id and quantity as the order lines (lines 92-94) and re-validates them. The cart is not cleared (`clearCart: model.Mode != "buynow"`, line 119).

**Where it is**

- `Controllers/CheckoutController.cs:51-73`, `92-94`, `118-120`
- `ViewModels/CheckoutViewModels.cs:12-15`
- `Views/Shared/_ProductCard.cshtml`, `Views/Products/Details.cshtml`, `Views/Checkout/Index.cshtml`
- `wwwroot/js/site.js:142-147` (copies the chosen quantity into the form)

**Requirement it satisfies**

Buy Now.

**Questions you may be asked**

- **Q: The product id comes from a hidden field. Can the user change it?** A: Yes, but then they simply buy another visible product at its real price. The price is never posted. If the total differs from what was displayed, the payment is refused (topic 1.5).
- **Q: Why GET for Buy Now?** A: It only shows a page. Nothing changes on the server until the POST `Confirm`.
- **Q: Does Buy Now empty my cart?** A: No.
- **Q: Can an admin use Buy Now?** A: No. The role check gives "access denied" (403).

**Show it live**

As a customer with items in the cart, open a product, set quantity 2, click Buy Now, pay with `4242 4242 4242 4242`. Then open the cart: it is unchanged.

### 1.5 Checkout and payment

**What it does**

The customer chooses card or PayPal, confirms the shipping details, and the server creates the order. The server decides what is bought and at which price. Stock can never go below zero, even with two buyers at the same moment. A double click or a refresh never creates a second order. A failed payment changes nothing.

Terms:

- A **transaction** is a group of database changes that succeed together or fail together. "Roll back" means undo everything in the group. "Commit" means make it final.
- **Atomic** means "all or nothing, with no visible half-way state".
- **Idempotent** means "doing it twice has the same result as doing it once".
- A **race condition** is a bug that appears only when two requests run at the same time.
- A **sandbox** is a test copy of a payment service. It behaves like the real one, with play money.

**How it works**

1. `GET /Checkout` (`Controllers/CheckoutController.cs:36-49`). An empty cart redirects back to the cart page.
2. `NewCheckoutAsync` creates a new `Guid` called `CheckoutId` (line 277). It is the idempotency key. The view puts it in a hidden field, together with the total that was displayed.
3. In the browser, `wwwroot/js/checkout.js` switches between card and PayPal (lines 16-24), formats the card number (lines 26-41), fills in a test card with one click (lines 48-55) and locks the button after the first submit (lines 58-65). When PayPal is chosen the card fields are disabled, so they are not sent at all (line 20). `wwwroot/js/motion.js:156-184` draws a picture of the card that follows the fields. That picture stays in the browser and never shows the security code.
4. `POST /Checkout/Confirm` (`Controllers/CheckoutController.cs:77`). First check: does an order with this `CheckoutId` already exist? If yes, redirect to its confirmation page (`Controllers/CheckoutController.cs:82-87`).
5. The server builds the order lines itself: from the database cart, or from the Buy Now fields (`Controllers/CheckoutController.cs:92-94`).
6. Card checks (`CheckCard`, `Controllers/CheckoutController.cs:291-301`): 15 or 16 digits with a correct Luhn checksum, one of the seven test cards, a security code of the right length, expiry not in the past. Luhn is the standard check-digit formula of real cards (`Services/PaymentSimulator.cs:50-63`). A real card passes Luhn but is not on the list, so it is refused with a clear message.
7. If anything is invalid, the form is shown again. The card number and the CVV are **not** sent back: both boxes come back empty and only their error messages are kept (`Controllers/CheckoutController.cs:303-323`).
8. With PayPal the customer now goes to PayPal's page and comes back (topic 1.7). Both ways end in the same method: `CheckoutService.PlaceOrderAsync` (`Services/CheckoutService.cs:48`). It checks the idempotency key again (lines 53-55).
9. It re-validates every line with fresh data: visible, in stock, quantity 1–20 (lines 57-75).
10. It builds the order in memory with server prices from `Pricing.EffectivePrice` (lines 77-100).
11. **Displayed-total check:** if the server total differs from the total the customer saw, it stops and shows the new total (lines 102-105).
12. It opens a transaction (line 108). For each line, in product-id order, it runs the conditional UPDATE (lines 113-117). If no row changed, somebody else took the stock: roll back and report (lines 119-124).
13. It looks for the order once more (lines 127-133). A parallel copy of the same request waited on the stock rows until now, so this check stops it before a second charge.
14. It charges (line 136). `ChargeAsync` is the one place that knows how each method is paid (lines 189-194). Not approved → roll back, so the stock returns (lines 137-141).
15. It inserts the order with the payment method and the transaction id, removes the bought lines from the cart, saves and commits (lines 143-152).
16. The controller redirects to `GET /Checkout/Confirmation/{id}` (`Controllers/CheckoutController.cs:131-138`). This is Post/Redirect/Get, so F5 repeats only the GET.

The conditional UPDATE (`Services/CheckoutService.cs:115-117`):

```csharp
int rows = await _db.Products
    .Where(p => p.Id == pid && !p.IsHidden && !p.IsDeleted && p.StockQuantity >= qty)
    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - qty));
```

EF Core sends one SQL statement: `UPDATE Products SET StockQuantity = StockQuantity - @qty WHERE Id = @id AND ... AND StockQuantity >= @qty`. The check and the change happen in the same statement. SQL Server locks the row until the transaction ends. A second buyer waits, then sees the lower stock, and gets 0 rows.

**Double submit.** Four layers:

- JavaScript locks the button (`wwwroot/js/checkout.js:61-64`, `wwwroot/js/site.js:109-116`).
- The controller and the service look for an existing order with this `CheckoutId` (`Controllers/CheckoutController.cs:82`, `Services/CheckoutService.cs:53`).
- The service looks again after it holds the stock rows and before it charges (`Services/CheckoutService.cs:127-133`).
- The unique index on `Orders.CheckoutId` (`Data/ShopDbContext.cs:81`). If a second INSERT still arrives, it fails with SQL error 2601 or 2627. The code rolls back its own stock change and returns the first order (`Services/CheckoutService.cs:157-166`).

**When the payment worked but the save failed.** The code gives the money back and tells the customer that nothing was charged. If the refund fails too, the customer gets the transaction id to contact the shop with (`Services/CheckoutService.cs:175-185`).

**What is stored about the card:** nothing. The card fields exist only in `CheckoutViewModel` (`ViewModels/CheckoutViewModels.cs:45-63`) during one request. `Order` has no card column (`Models/Order.cs:12-41`). It stores the method ("Card" or "PayPal") and a transaction id such as `CARD-` plus random letters, never a card number. The log lines contain order id, user id and checkout id (`Services/CheckoutService.cs:154`).

**Where it is**

- `Controllers/CheckoutController.cs:17-18`, `36-49`, `75-139`, `253-331`
- `Services/CheckoutService.cs:45-209`
- `Services/PaymentSimulator.cs:6-63`
- `ViewModels/CheckoutViewModels.cs:7-64`
- `Data/ShopDbContext.cs:56`, `81`, `85-86`
- `wwwroot/js/checkout.js:5-73`, `wwwroot/js/motion.js:156-184`
- `Views/Checkout/Index.cshtml`, `Views/Checkout/Confirmation.cshtml`

**Requirement it satisfies**

Simulated checkout/payment with atomic stock updates, an idempotent unique checkout id and predictable success/failure; card numbers never stored; HTTPS on payment.

**Questions you may be asked**

- **Q: Two customers buy the last unit at the same moment. What happens?** A: Both pass the first check. Both start a transaction. The first UPDATE changes 1 row and locks it. The second waits, then its `WHERE StockQuantity >= 1` is false, so 0 rows. It rolls back and shows "was just bought by another customer". One order exists. Stock is 0.
- **Q: Why not read the stock, check it in C#, then save the new value?** A: Between the read and the save another request can change it. That is the race condition. One conditional UPDATE has no gap.
- **Q: What does the unique checkout id protect against?** A: Double click, F5 on the POST, Back + submit again, and two parallel copies of the same request.
- **Q: The payment fails. Why is the stock not reduced?** A: The payment runs inside the same transaction, after the stock UPDATE. A decline calls `RollbackAsync` (`Services/CheckoutService.cs:139`).
- **Q: The total is posted from the browser. Is that not trusting the client?** A: No. The server never uses it as the price. It only compares it. If it is different, the order is refused. A fake value can only cause a refusal.
- **Q: Why is the UPDATE done in product-id order?** A: So two orders with the same products always lock rows in the same order. That avoids a deadlock (two transactions waiting for each other).
- **Q: What if I type my real card?** A: The server refuses it: "This shop accepts test cards only". Nothing is stored and nothing is charged (`Controllers/CheckoutController.cs:295-296`).
- **Q: Which cards should I use in the demo?** A: `4242 4242 4242 4242` for success and `4000 0000 0000 0002` for a decline. The page has a button for each card, so you do not have to type.

**Show it live**

Click the test card that ends in `0002` and pay: the page shows "declined" and the stock on the product page is unchanged. Click `4242 4242 4242 4242` and pay: the order is created. Press F5 on the confirmation page, then press Back and submit again: you land on the same order number and the stock dropped only once. While you type, point at the card picture: it turns over when you enter the security code.


### 1.6 Orders and cancellation

**What it does**

A customer sees a list of their own orders and the details of each. A customer can cancel an order while it is Pending or Processing. The items go back to stock and the payment is refunded exactly once, even if the cancel request is sent twice.

**How it works**

1. `OrdersController` is `[Authorize(Roles = Role.Customer)]` (`Controllers/OrdersController.cs:11`).
2. `Index` loads only orders with the current user id (lines 25-32).
3. `Details` returns 404 if the order does not exist and `Forbid()` if it belongs to someone else (lines 36-38).
4. `Cancel` is a POST with an anti-forgery token (line 42). It calls `CheckoutService.CancelOrderAsync` (`Services/CheckoutService.cs:213`).
5. The service loads the order for this user (lines 215-217) and opens a transaction (line 219).
6. It runs a conditional UPDATE: set status to Cancelled and payment status to "Refunded" **only if** the status is still Pending or Processing (lines 220-225).
7. If 0 rows changed, the order was already cancelled or shipped: roll back and return a message (lines 226-231).
8. Otherwise it adds each quantity back to the product stock with an atomic increment (lines 233-238).
9. The refund is the last step before the commit (line 241). For PayPal the server asks PayPal to give the money back. For a test card there is nobody to ask. If PayPal refuses, everything is rolled back: the order stays active and the customer reads why (lines 242-246). Otherwise the change is committed (line 247).

This is the same idea as the checkout: the status change is the "lock". Only one request can change Pending → Cancelled. So only one request restores the stock.

**Where it is**

- `Controllers/OrdersController.cs:11-53`
- `Services/CheckoutService.cs:196-249`
- `Models/Order.cs:3-10` (the five statuses)
- `Views/Orders/Index.cshtml`, `Views/Orders/Details.cshtml`

**Requirement it satisfies**

Customer order history; customers cannot see other customers' orders (403); bonus: cancellation with stock restore.

**Questions you may be asked**

- **Q: What if I send the cancel request twice?** A: The second UPDATE finds no Pending/Processing row, changes 0 rows, and the stock is not touched again.
- **Q: Can I open `/Orders/Details/3` if order 3 is not mine?** A: No. The action returns `Forbid()`. The browser ends on the access-denied page with status 403.
- **Q: Is a refund really made?** A: No real money exists here. A PayPal order is refunded at PayPal's sandbox (or in the demo wallet), with PayPal's own refund call. A card order only gets the text "Refunded".
- **Q: Does a cancelled order still count for popularity and revenue?** A: No. Both count only orders with payment status "Paid" (`Services/CatalogService.cs:50`, `Controllers/AdminController.cs:39`).
- **Q: Can a shipped order be cancelled?** A: No. Only Pending or Processing.

**Show it live**

Note the stock of a product. Buy 2 units. The stock drops by 2. Open the order and click "Cancel order". The stock is back. Try the URL of another customer's order id: access denied.

### 1.7 PayPal

**What it does**

The customer can pay with PayPal instead of a card. The shop has two versions of the same thing, and `Program.cs` picks one at start-up:

| Version | When | What the customer sees |
|---|---|---|
| Demo wallet (`PayPalDemoGateway`) | No PayPal keys are set. This is how the project runs now | A page inside our site that plays the role of PayPal. It says clearly that it is not PayPal and never asks for a password |
| PayPal Sandbox (`PayPalSandboxGateway`) | Both PayPal keys are in user-secrets | PayPal's own test website, with play money |

Both follow the same interface, `IPayPalGateway` (`Services/IPayPalGateway.cs:20-31`). An **interface** is a list of methods that a class promises to have. The checkout code calls the interface, so it does not know which version is running.

**How it works**

1. **Create.** After the same checks as for a card, `StartPayPalAsync` asks PayPal to open a payment for the server's total (`Controllers/CheckoutController.cs:145-168`). Nothing is charged and no stock is taken yet.
2. The server remembers the checkout in the session under `PayPal:` + the payment id (`Controllers/CheckoutController.cs:158-160`, `ViewModels/CheckoutViewModels.cs:66-70`). The customer cannot change it on the way, because it never goes to the browser.
3. **Approve.** The browser is sent to PayPal's page (or to the demo wallet, `Controllers/CheckoutController.cs:210-224`). The customer approves, declines or cancels there.
4. PayPal sends the customer back to `GET /Checkout/PayPalReturn?token=...` (`Controllers/CheckoutController.cs:172-198`). **This address proves nothing**: anybody could type it.
5. **Capture.** `PlaceOrderAsync` runs as for a card, and the charge step calls `CaptureAsync` from server to server (`Services/CheckoutService.cs:192`). Only PayPal's own answer creates the order.
6. The capture id is saved in `Order.PaymentReference`. A later cancellation uses it for the refund.

What happens when something goes wrong:

| Case | What the shop does | Code |
|---|---|---|
| The customer cancels at PayPal | Back to checkout with a message. The items are still there | `Controllers/CheckoutController.cs:201-208` |
| PayPal declines | Roll back. Stock unchanged, no order | `Services/CheckoutService.cs:137-141` |
| PayPal does not answer | Roll back, and a "try again" link. Trying again cannot charge twice | `Services/CheckoutService.cs:167-174` |
| The customer opens the return address twice | The same order is shown | `Services/CheckoutService.cs:53-55` |
| Two return requests run in parallel | One order, one charge | `Services/CheckoutService.cs:127-133` |

**Why a repeated capture is safe.** Every call to PayPal carries the header `PayPal-Request-Id`. It is PayPal's idempotency key: the same key returns the first answer again (`Services/PayPalSandboxGateway.cs:84`, `165`).

**Keys and safety.** The client id and the secret are read from user-secrets and are used only by the server (`Services/PayPalSandboxGateway.cs:140-158`). The shop refuses to start with PayPal's live address (`Services/PayPalOptions.cs:17-27`, `Program.cs:80`), so it can never move real money.

**Where it is**

- `Controllers/CheckoutController.cs:141-251`
- `Services/IPayPalGateway.cs:1-31`, `Services/PayPalDemoGateway.cs:9-85`, `Services/PayPalSandboxGateway.cs:20-217`, `Services/PayPalOptions.cs:4-28`
- `Program.cs:75-93`
- `Views/Checkout/PayPalDemo.cshtml`
- `appsettings.json:15-21`

**Requirement it satisfies**

Bonus: an external payment sandbox. **Be honest here.** The code is ready, but the bonus asks for an *approved* external sandbox: you still need PayPal keys and the lecturer's approval.

**Questions you may be asked**

- **Q: Is PayPal really connected?** A: Today the demo wallet runs, because no keys are set. The code for the real sandbox is complete and was tested against a local stand-in for PayPal's server, not against PayPal itself. Say this first, before you are asked.
- **Q: Why not trust the return address?** A: A customer could type it without paying. The money is taken by our server's own call to PayPal, and only that answer counts.
- **Q: What if the customer changes the cart while PayPal's page is open?** A: The order uses the lines and the total that were saved when the payment was opened. If a price changed meanwhile, the total check stops the order before the capture.
- **Q: Where is the secret?** A: In user-secrets on the server PC. It is sent only from our server to PayPal.
- **Q: How do I switch to the real sandbox?** A: Set `PayPal:ClientId` and `PayPal:ClientSecret` with `dotnet user-secrets set`, restart, and press "Test PayPal connection" on the admin dashboard. The steps are in `README.md`, section "Payments".

**Show it live**

Buy a product, choose PayPal, press "Simulate a declined payment": you are back at checkout and the stock did not change. Try again and approve: the order page says PayPal and Paid. Cancel the order: it says Refunded and the stock is back.

### 1.8 The ribbon and the 3D view

**What it does**

Three things move in the shop, and all of them are our own code:

- **The ribbon.** A brush stroke of light runs down behind the page and draws itself while you scroll. It is on the home page, the product list, the product pages and the login and register pages. It passes under the category menu and the cards, so it never runs through their words.
- **Small movements.** The product picture grows from the list into its own page and flies into the cart when you add it. The card on the checkout page fills in while you type.
- **The 3D view.** A product with one of our illustrations can be turned by hand on its page, and a laptop also opens and closes. These are the 34 older products: 16 are on show and 18 are hidden. The 12 products with the makers' photos have no 3D view.

Terms:

- **WebGL** is the part of the browser that lets JavaScript use the graphics card. The ribbon uses WebGL 1, the 3D view WebGL 2.
- A **shader** is a small program that runs on the graphics card, once for every pixel.
- **Ray marching** is a way to draw 3D without a 3D file: for every pixel we walk along a ray until we touch the product.

**How it works**

1. **The ribbon** (`wwwroot/js/ribbon.js`) is a smooth line through a few points, made into a strip of triangles (`strip`, `wwwroot/js/ribbon.js:51-67`). A shader paints the hairs of the brush on it (`paint`, `wwwroot/js/ribbon.js:29-48`). The scroll position decides how much of the strip is drawn (`goal`, `wwwroot/js/ribbon.js:125-131`). Without WebGL a still picture of the light is shown instead (`wwwroot/js/ribbon.js:152-153`). On the home page the ribbon goes around the outside of the iPhone card and comes back next to the product list (`wwwroot/js/ribbon.js:77-79`).
2. **The 3D view** has no 3D files and no 3D library. A product is a function `map(p)` that answers one question: how far is point p from the product? `wwwroot/3d/shapes.js` has the families (laptop, phone or tablet, headphones, watch) and `wwwroot/3d/models.js` has the measurements and colours of the 34 products.
3. The graphics card walks along the ray of each pixel. It asks `map` for the distance and moves forward by that much, up to 110 times (`march`, `wwwroot/3d/shader.js:81-84`). That distance is always safe, because nothing is closer.
4. Where the ray touches the product, the shader works out the light, the mirror image of the lamps and the shade.
5. The screens are drawn on a normal 2D canvas (`wwwroot/3d/screens.js`), with the visitor's real time and date.
6. `wwwroot/js/motion.js:13-20` loads the 3D code only when a page needs it. The live product starts exactly on top of the illustration. A product with a photo has nothing to load.
7. **If anything is missing, the picture stays.** `start()` returns false when there is no WebGL, no real graphics card, or the computer is too slow (`wwwroot/3d/viewer.js:38-69`, `129-142`).
8. While the product moves, a slow card draws fewer pixels. When it stands still, the picture is refined until the edges are smooth. When it is off the screen, nothing is drawn (`wwwroot/3d/viewer.js:109-126`, `83`).
9. Whoever turned on "show fewer animations" in Windows or on the phone gets no automatic movement: the ribbon behind the page is complete at once. Turning a 3D product by hand still works.

**Where it is**

- `wwwroot/js/ribbon.js:51-67` (the strip), `69-95` (its way over the page, and in the box on the login and register pages), `97-150` (drawing)
- `wwwroot/3d/viewer.js`, `wwwroot/3d/shader.js`, `wwwroot/3d/shapes.js`, `wwwroot/3d/models.js`, `wwwroot/3d/screens.js`
- `wwwroot/js/motion.js:23-111` (3D on the product page), `114-136` (3D in the list), `139-153` (fly to the cart), `156-184` (payment card)
- `wwwroot/js/pages.js:9-38` (the picture that grows into its page; Chrome and Edge)

**Requirement it satisfies**

None. This is extra. The shop is complete without it, and every page works the same when it is off.

**Questions you may be asked**

- **Q: Which library did you use?** A: None. It is plain WebGL: about 770 lines for the 3D view and about 150 for the ribbon. That is also why it works without internet.
- **Q: Does it slow the server down?** A: No. The server only sends small static files. The drawing is done by the visitor's graphics card.
- **Q: What if the computer has no graphics card?** A: The normal product picture stays, and everything else works. Without WebGL a still picture takes the place of the ribbon.
- **Q: Why do some products have no 3D view?** A: 12 products have real photos, and a photo cannot be turned. A 3D view needs the measurements of the product in `models.js`, and we made those only for the 34 older products.
- **Q: Is the iPhone on the home page a 3D model?** A: No. It is one still picture (`wwwroot/images/iphones.webp`) on a card (`Views/Home/_PhoneScene.cshtml`). Its background is transparent, so the same picture works in the light and the dark look. The ribbon around the phones is part of the picture.
- **Q: The admin adds a new product. Is it in 3D?** A: No. It shows the picture that the admin uploaded.
- **Q: Is the card picture at checkout safe?** A: It is text on the page, drawn by JavaScript. Nothing is sent before you press the button, and the security code is shown only as dots.

**Show it live**

Open the home page and scroll slowly: the ribbon draws itself behind the page. For the 3D view open Laptops → Dell XPS 14. Drag it with the mouse, press "Close the lid" and "Open the lid", then "Zoom in".

### 1.9 Reviews by purchasers

**What it does**

Everyone can read the reviews at the bottom of a product page. Only a customer who bought the product and paid for it can write one: 1 to 5 stars and, if they want, a text of up to 1,000 characters. The average is shown under the product name and above the reviews.

**How it works**

1. The product page asks `ReviewService.ForProductAsync` for the reviews, the average and whether this visitor may write one (`Controllers/ProductsController.cs:60`, `Services/ReviewService.cs:27-40`).
2. **Who may write.** `HasBoughtAsync` looks for an order item of this product in a paid order of this customer (`Services/ReviewService.cs:15-16`). The form is shown only then. The server checks it again when the review is saved (`Services/ReviewService.cs:45-46`), so a hand-made request does not help.
3. **Saving.** `POST /Reviews/Save` needs the Customer role and the anti-forgery token (`Controllers/ReviewsController.cs:22-39`). A first review is added; a second one changes the first (`Services/ReviewService.cs:47-51`). Afterwards the server redirects back to the reviews (PRG).
4. **One per customer and product.** A unique index on `ProductId` + `UserId` guards it in the database (`Data/ShopDbContext.cs:109`). With several clicks at the same moment one INSERT succeeds. A request that comes later changes the same row, and one that lost the race gets the message "Your review was already saved" (`Services/ReviewService.cs:57-61`).
5. **Stars from 1 to 5.** The ViewModel checks it (`ViewModels/ReviewViewModels.cs:11-13`), and the CHECK constraint `CK_Review_Rating` repeats it (`Data/ShopDbContext.cs:112`).
6. **A cancelled order.** The purchase is checked again each time the reviews are shown (`Services/ReviewService.cs:22-24`). When the order is cancelled, the review is no longer shown. It stays in the table, and comes back if the customer buys the product again.
7. **Deleting.** A customer can delete only their own review, an admin any review (`Services/ReviewService.cs:65-66`).
8. **The name.** "Noa Levi" is shown as "Noa L." (`Services/ReviewService.cs:69-73`).

The order page has a link "Write a review" next to each product that was paid for and is still in the shop (`Views/Shared/_OrderItems.cshtml`).

**The first 7 reviews are demo data.** The seeder writes them in the name of the demo customers (`Data/DbSeeder.cs:132-152`). Nobody real wrote them. Say so if you are asked.

**Where it is**

- `Models/Review.cs`, `Services/ReviewService.cs`, `Controllers/ReviewsController.cs`, `ViewModels/ReviewViewModels.cs`
- `Views/Products/_Reviews.cshtml` (the block on the product page), `Views/Shared/_Stars.cshtml`
- `Data/ShopDbContext.cs:105-113` (the rules of the table)

**Requirement it satisfies**

Bonus: reviews by customers who bought the product.

**Questions you may be asked**

- **Q: How do you know that the writer really bought the product?** A: The server looks for a paid order of this customer with this product, when the page is shown and again when the review is saved. The browser is not asked.
- **Q: A customer buys, writes a review and cancels the order. What happens?** A: The review disappears from the page, because the order is no longer "Paid".
- **Q: I click "Post review" four times. Four reviews?** A: No. The unique index lets one row in. The other requests change that same review or get a message.
- **Q: Somebody writes `<script>` in a review. Does it run?** A: No. Razor encodes the text (`Views/Products/_Reviews.cshtml`), so the page shows the characters and does not run them.
- **Q: Does deleting a user or a product leave reviews behind?** A: No, the foreign keys are Cascade. The shop itself only marks a product as removed, and then its page is a 404.
- **Q: Tell us about a bug you found.** A: The right arrow key moved the choice one star down. The stars were written from 5 to 1 in the HTML, because older CSS can only colour elements that come after the chosen one. Now they are written from 1 to 5, and the CSS selector `:has()` colours the stars before the chosen one (`wwwroot/css/site.css`). It was found and fixed before the shop got the new version.

**Show it live**

Log in as the demo customer Noa (the login is in `README.md`). Open Apple AirPods Pro 2 and press "Reviews" at the top of the page: three reviews, and a form with the customer's own one. Change the stars and save. Then open a product that Noa did not buy: there is no form, only the sentence "Only customers who bought this product can review it."

## Part 2 – Student B: accounts, security, admin, AI, HTTP

### 2.1 Registration, login, logout

**What it does**

Users register with name, e-mail and password. Passwords are stored only as a hash. After login the browser holds an encrypted cookie with the user's identity and role. On every request the server checks that the user still exists.

Terms:

- A **hash** is a one-way transformation. You cannot get the password back from it. A **salt** is random data added per user, so equal passwords give different hashes.
- A **claim** is one fact about the user stored in the cookie, for example "role = Customer".
- **Cookie authentication**: after login the server sends a cookie; the browser returns it with every request; the server rebuilds the user from it.

**How it works**

1. **Register:** `POST /Account/Register` (`Controllers/AccountController.cs:74`). The rules are in `RegisterViewModel` (`ViewModels/AccountViewModels.cs:21-53`): name 2–80 letters, valid e-mail, password 8–64 characters with at least one letter and one digit, confirmation must match.
2. The e-mail is trimmed and lower-cased. If it exists, an error is added (`Controllers/AccountController.cs:76-78`).
3. The new user always gets the Customer role (`Controllers/AccountController.cs:82-91`). Nobody can register as admin.
4. `PasswordHasher<User>.HashPassword` creates the hash (`Controllers/AccountController.cs:92`). This is the ASP.NET Core Identity hasher (PBKDF2 with a random salt).
5. If two identical registrations arrive together, the unique e-mail index throws and the user sees a friendly message (`Controllers/AccountController.cs:94-102`).
6. The user is signed in and the guest cart is merged (`Controllers/AccountController.cs:104-105`). In the browser, `wwwroot/js/account.js` helps with the form: the eye button shows the password (lines 5-11), and the three password rules are ticked off while you type (lines 13-21). These are only a help. The server checks everything again.
7. **Login:** `POST /Account/Login` (`Controllers/AccountController.cs:39`). It finds the user by e-mail and calls `VerifyHashedPassword` (lines 44-46). The error text is the same for a wrong e-mail and a wrong password (line 48).
8. `SignInAsync` (`Controllers/AccountController.cs:136-149`) creates four claims: id, name, e-mail, role. It writes the cookie. "Remember me" makes the cookie persistent.
9. A customer's guest cart is merged; an admin's guest cart is dropped (lines 53-56). The return URL is used only if it is local (line 59).
10. **Logout** is a POST (`Controllers/AccountController.cs:111`). It deletes the auth cookie and clears the session (lines 114-115).
11. **Per-request check:** `OnValidatePrincipal` (`Program.cs:41-51`) looks in the database for a user with this id and this role. If there is none (database recreated, account removed, role changed), the cookie is rejected and the user is signed out.

Cookie settings (`Program.cs:33-40`): name `FreeMarket.Auth`, `HttpOnly` (JavaScript cannot read it), `Secure` always (sent only over HTTPS), lifetime 7 days, sliding expiration (the lifetime is renewed while the user is active).

**Where it is**

- `Controllers/AccountController.cs:31-64` (login), `67-109` (register), `111-118` (logout), `136-149` (claims)
- `ViewModels/AccountViewModels.cs:5-53`
- `Program.cs:30-52`
- `Services/CurrentUser.cs:8-14` (`GetUserId`, `IsAdmin`)
- `Models/User.cs:21-23`
- `Views/Account/Login.cshtml`, `Views/Account/Register.cshtml`, `Views/Account/_AccountPanel.cshtml` (the picture side of both pages), `Views/Account/Profile.cshtml`, `wwwroot/js/account.js`

**Requirement it satisfies**

Admin and Customer roles; cookies; validation on client and server; secure handling of passwords.

**Questions you may be asked**

- **Q: How are passwords stored?** A: Only as a salted PBKDF2 hash made by `PasswordHasher<User>`. The plain password is never saved.
- **Q: What is inside the auth cookie?** A: The four claims, encrypted and signed by ASP.NET Core Data Protection. The user cannot read or change it.
- **Q: Why do you check the database on every request?** A: The cookie is valid for 7 days. Without the check, a user removed from the database would still be "logged in".
- **Q: Why the same error for wrong e-mail and wrong password?** A: So an attacker cannot find out which e-mails are registered.
- **Q: Why is `Url.IsLocalUrl` used?** A: To stop an "open redirect": a link that logs you in and then sends you to another site.
- **Q: Why did you not use full ASP.NET Core Identity?** A: The project needs only two roles and a login. A small hand-written version is easier to explain. We reuse Identity's password hasher, the hard part.

**Show it live**

Register with a short password: the rules under the field are not all ticked, and the client shows the error at once. Then log in and open DevTools → Application → Cookies: show `FreeMarket.Auth` with HttpOnly and Secure ticked.

### 2.2 Authorization: who can reach what

**What it does**

Authentication answers "who are you?". Authorization answers "are you allowed?". Controllers are marked with `[Authorize]` and a role. Inside the actions, data is also filtered by the user id.

**How it works**

| Area | Who | Reference |
|---|---|---|
| Home, Products, Cart, Chat | everyone (guests too) | no `[Authorize]` on these controllers |
| Checkout | Customer only, HTTPS only | `Controllers/CheckoutController.cs:17-18` |
| Orders | Customer only | `Controllers/OrdersController.cs:11` |
| Writing a review | Customer only, and only after buying the product | `Controllers/ReviewsController.cs:22` |
| Deleting a review | The customer who wrote it, or an admin | `Controllers/ReviewsController.cs:41` |
| Profile | any logged-in user | `Controllers/AccountController.cs:127` |
| Admin, AdminProducts, AdminCategories, AdminOrders, AdminCustomers | Admin only | `Controllers/AdminController.cs:12`, `Controllers/AdminProductsController.cs:12`, `Controllers/AdminCategoriesController.cs:9`, `Controllers/AdminOrdersController.cs:11`, `Controllers/AdminCustomersController.cs:10` |

1. A **guest** opens a protected page. The cookie handler answers with a redirect (302) to `/Account/Login?ReturnUrl=...` (`Program.cs:33`). So the browser does not see a 401; it sees a redirect.
2. A **logged-in user with the wrong role** opens a page. The handler redirects to `/Account/AccessDenied` (`Program.cs:35`). That action sets status **403** and shows a page (`Controllers/AccountController.cs:121-125`).
3. **Own data only:** order queries include `o.UserId == userId` (`Controllers/OrdersController.cs:29`, `38`; `Controllers/CheckoutController.cs:259`).
4. **Admins cannot buy:** `CartService.AddAsync` refuses an admin (`Services/CartService.cs:91`), and Checkout needs the Customer role.

**Where it is**

- `[Authorize]` attributes listed in the table
- `Program.cs:33-35`, `53`, `142-143`
- `Controllers/AccountController.cs:121-125`
- `Controllers/OrdersController.cs:34-40`

**Requirement it satisfies**

Admin and Customer roles; correct HTTP status codes (403, 404).

**Questions you may be asked**

- **Q: A customer types `/Admin` in the address bar. What happens?** A: The role check fails, the browser is redirected to the access-denied page, and that page has status 403.
- **Q: Where is the role checked, in the view or on the server?** A: On the server, by `[Authorize(Roles=...)]`. The views also hide menu items, but that is only comfort, not security.
- **Q: Difference between 401 and 403?** A: 401 = "we do not know who you are". 403 = "we know you, but you may not". With cookie authentication the 401 case becomes a redirect to the login page.
- **Q: Could a customer change the order id in the URL?** A: They can try. `Details` compares the owner and returns `Forbid()`. `Confirmation` returns 404.
- **Q: Can guests use the AI chat?** A: Yes. `ChatController` has no `[Authorize]`.

**Show it live**

Log in as a customer and open `/Admin`. Show the access-denied page and, in DevTools → Network, the 302 followed by the 403.

### 2.3 Anti-forgery on forms and on fetch

**What it does**

It protects against CSRF (Cross-Site Request Forgery). CSRF is when another website makes your browser send a request to our shop while you are logged in. The browser adds your cookies automatically, so the shop would think it was you. An **anti-forgery token** is a secret value that only our own pages know. Every POST must carry it.

**How it works**

1. Every state-changing action has `[ValidateAntiForgeryToken]`. Examples: `Controllers/CartController.cs:18`, `30`, `41`, `67`, `77`; `Controllers/CheckoutController.cs:76`; `Controllers/AccountController.cs:38`, `73`, `111`; `Controllers/ChatController.cs:41`, `162`; `Controllers/ReviewsController.cs:22`, `41`; all admin POST actions.
2. **HTML forms:** the Razor form tag helper adds a hidden field `__RequestVerificationToken` to every POST form automatically. ASP.NET Core also sets a matching anti-forgery cookie.
3. **fetch calls:** `Views/Shared/_Layout.cshtml` renders one hidden token on every page. `FreeMarket.token()` reads it (`wwwroot/js/site.js:6-9`). `postJson` sends it in the header `RequestVerificationToken` (`wwwroot/js/site.js:16-20`). The chat "clear" call does the same (`wwwroot/js/chat.js:40`).
4. The server compares the token from the field or header with the cookie. If one is missing or wrong, the action does not run and the answer is 400.
5. Another website cannot read our page, so it cannot know the token.

**Where it is**

- `wwwroot/js/site.js:6-30`
- `wwwroot/js/chat.js:40`
- `Views/Shared/_Layout.cshtml` (hidden token for JavaScript)
- `[ValidateAntiForgeryToken]` on every POST action (see step 1)

**Requirement it satisfies**

Secure forms; correct status code (400) for a forged request.

**Questions you may be asked**

- **Q: Why is logout a POST with a token?** A: Otherwise any site could log you out with a hidden image link.
- **Q: GET requests have no token. Is that a problem?** A: No. Our GET actions only read data. They change nothing.
- **Q: Why a header for fetch and not a form field?** A: The body is JSON, not a form. The framework accepts the token in the `RequestVerificationToken` header.
- **Q: What does the user see if the token is wrong?** A: Status 400. For a page it is the friendly "The request was not valid" page. For the cart it is the message "Could not update the cart. Please reload the page" (`wwwroot/js/cart.js:23-28`).
- **Q: Is the anti-forgery token the same as the login cookie?** A: No. The login cookie proves who you are. The token proves the request came from our own page.

**Show it live**

In DevTools → Network click the `AddJson` request and show the `RequestVerificationToken` request header. Then view the page source of the cart and show the hidden `__RequestVerificationToken` field in a form.

### 2.4 HTTPS, HSTS and RequireHttps

**What it does**

HTTPS encrypts everything between browser and server: passwords, cookies, card numbers. The site redirects HTTP to HTTPS, marks its cookies "Secure" and puts an extra guard on the checkout controller.

**HSTS** (HTTP Strict Transport Security) is a response header that tells the browser: "for the next N days, use only HTTPS for this site".

**How it works**

1. The site listens on `https://localhost:7243` and `http://localhost:5243` (`Properties/launchSettings.json:8`).
2. `app.UseHttpsRedirection()` (`Program.cs:138`) answers every HTTP request with a redirect to the HTTPS address.
3. `[RequireHttps]` on `CheckoutController` (`Controllers/CheckoutController.cs:18`) is a second guard just for payment. A non-HTTPS GET is redirected; a non-HTTPS POST is refused with 403.
4. Both cookies use `CookieSecurePolicy.Always` (`Program.cs:38`, `63`). The browser never sends them over plain HTTP.
5. HSTS is configured for 30 days (`Program.cs:111`) and switched on only outside Development (`Program.cs:124-128`). **Be honest:** in the demo we run in Development on localhost, so the HSTS header is not sent. ASP.NET Core also skips HSTS for localhost by design.
6. The certificate on localhost is the .NET development certificate (`dotnet dev-certs https --trust`). It is self-signed and trusted only on this PC.
7. The server-to-AI call also uses HTTPS (`appsettings.json:6`).

**Where it is**

- `Program.cs:38`, `63`, `111`, `124-128`, `138`
- `Controllers/CheckoutController.cs:18`
- `Properties/launchSettings.json:8`

**Requirement it satisfies**

HTTPS; secure payment page; secure cookies.

**Questions you may be asked**

- **Q: Why HTTPS on localhost? Nobody can listen.** A: The course asks for it, and it makes development equal to production: Secure cookies work only on HTTPS, and we see mixed-content problems early.
- **Q: Is HSTS active in your demo?** A: No. It is configured but only used outside Development, and never for localhost. We say so openly.
- **Q: What is the difference between HTTPS redirection and HSTS?** A: Redirection is done by the server on each HTTP request. HSTS makes the browser itself refuse HTTP, so even the first request is protected.
- **Q: Why `[RequireHttps]` if you already redirect everything?** A: Defence in depth. If someone removed the middleware, the payment controller would still refuse HTTP.
- **Q: What does the "Secure" flag on a cookie do?** A: The browser sends the cookie only over HTTPS.

**Show it live**

Type `http://localhost:5243` in the address bar. The browser ends on `https://localhost:7243`. Show the redirect in DevTools → Network (enable "Preserve log").

### 2.5 Sessions and cookies

**What it does**

HTTP is stateless: each request stands alone. Cookies and sessions give the site a memory. A **cookie** is a small value the browser stores and sends back. A **session** is data kept on the server; the browser holds only a cookie with the session id.

**How it works**

1. Session is switched on in `Program.cs:56-64` and `Program.cs:141`. The data is kept in server memory (`AddDistributedMemoryCache`).
2. The session holds three things: the guest cart under `GuestCart` (`Services/CartService.cs:16`), the chat history under `ChatHistory` (`Controllers/ChatController.cs:18`) and, while a customer is at PayPal, the checkout that is waiting for them under `PayPal:` + the payment id (`Controllers/CheckoutController.cs:158-160`). All are JSON strings. The waiting checkout holds product ids, quantities, the total and the shipping details, never card data.
3. The session ends after 2 hours without requests (`Program.cs:60`), on logout (`Controllers/AccountController.cs:115`) and when the server restarts.

| Cookie | What it holds | Set in |
|---|---|---|
| `FreeMarket.Auth` | Encrypted login ticket with the claims (id, name, e-mail, role). 7 days, sliding. HttpOnly, Secure | `Program.cs:36-40` |
| `FreeMarket.Session` | Only the session id. The data is on the server. HttpOnly, Secure, marked essential | `Program.cs:59-63` |
| Anti-forgery cookie (name starts with `.AspNetCore.Antiforgery`) | Half of the anti-forgery token pair | created by the framework |
| TempData cookie (`.AspNetCore.Mvc.CookieTempDataProvider`) | A one-time message between a redirect and the next page | created by the framework when `TempData` is used |

The last two names are framework defaults. They are not set in our code. Check them in DevTools before the defense.

**Where it is**

- `Program.cs:30-52`, `56-65`, `141`
- `Services/CartService.cs:227-236`
- `Controllers/ChatController.cs:169-181`

**Requirement it satisfies**

Cookies and sessions.

**Questions you may be asked**

- **Q: Is the cart inside the cookie?** A: No. The cookie holds only a session id. The cart JSON is in server memory.
- **Q: What does HttpOnly protect against?** A: A script injected into the page (XSS) cannot read the cookie.
- **Q: What happens to guest carts when the server restarts?** A: They are lost, because the session store is in memory. Customer carts are in the database and survive.
- **Q: What is sliding expiration?** A: Each visit can renew the 7-day lifetime. The cookie expires only after 7 days without a visit.
- **Q: What does "Remember me" change?** A: Without it the auth cookie is deleted when the browser closes. With it the cookie is kept on disk until it expires.
- **Q: Would in-memory session work with two servers?** A: No. A shared store (Redis or SQL Server) would be needed.

**Show it live**

DevTools → Application → Cookies → `https://localhost:7243`. Add a product as a guest: `FreeMarket.Session` appears. Log in: `FreeMarket.Auth` appears. Log out: it is gone.

### 2.6 Admin: products, images, discounts, stock

**What it does**

The admin can create and edit products, hide them, remove them (soft delete), restore them, upload an image, set a discount and add stock. Every rule is checked on the server and, as a last defence, by the database.

**Compare-and-swap** means: "change the value to B only if it is still A". If someone changed it in the meantime, nothing is written.

**How it works**

1. The whole controller is admin-only (`Controllers/AdminProductsController.cs:12`).
2. **List:** `Index` filters by `show` = active, visible, hidden, deleted or all, and by name (`Controllers/AdminProductsController.cs:28-43`).
3. **Create:** the form rules are in `ProductFormViewModel` (`ViewModels/AdminViewModels.cs:9-63`): name 3–100, description 10–2000, price ₪0.01–₪100,000 with at most 2 decimals, stock 0–100,000, specifications required.
4. `ValidateCommonAsync` adds: an image is required for a new product, the category must exist, the name must be unique among active products, the image rules (`Controllers/AdminProductsController.cs:267-299`). The database repeats the name rule with a unique index (`Data/ShopDbContext.cs:51`): if two admins save the same name at the same moment, the second save fails with SQL error 2601 or 2627 and the form shows the same "Another product already has this name" message (`Controllers/AdminProductsController.cs:63-68`, `135-141`, `355-356`). From here on, plain line numbers in this list mean `Controllers/AdminProductsController.cs`.
5. **Image upload rules:** extension `.jpg`, `.jpeg`, `.png`, `.webp` or `.gif` (line 15), size up to 2 MB (line 16), and the first bytes of the file must be the signature of that picture type (`LooksLikeImageAsync`, lines 328-343): JPEG starts with `FF D8 FF`, PNG with `89 50 4E 47`, GIF with `GIF87a` or `GIF89a`, WEBP with `RIFF` and `WEBP`. A text file renamed to `photo.jpg` is refused. The file is saved in `wwwroot/uploads` under a new random name (`Guid`), never under the user's file name (lines 312-322). When a picture is replaced, the old uploaded file is deleted if no other product uses it (lines 142-144, `DeleteUpload` lines 346-352). An image URL must start with `/` or be an http(s) address (lines 290-298).
6. **Edit and the stale-form check:** the form remembers the stock it showed (`OriginalStockQuantity`). On save, the stock is changed with `UPDATE ... WHERE StockQuantity == shown` (lines 101-107). If a customer bought a unit meanwhile, 0 rows change and the admin gets "The stock changed while you were editing" with the current number (lines 108-122). Nothing is saved.
7. **Hide / show:** `ToggleHidden` flips `IsHidden` (lines 151-161).
8. **Remove:** `Delete` sets `IsDeleted = true` and removes the product from open carts. Both changes are inside one transaction, so they succeed or fail together (lines 165-177). Old orders keep their link.
9. **Restore:** brings a removed product back as hidden, so the admin can review it first (lines 180-202). It is refused if another active product has the same name.
10. **Restock:** adds 1–10,000 units with an atomic increment `StockQuantity = StockQuantity + amount` (`Controllers/AdminProductsController.cs:206-221`, `ViewModels/AdminViewModels.cs:98-104`).
11. **Discount:** percent 1–90, end after start, at most 7 days long, end not in the past (`ViewModels/AdminViewModels.cs:65-96`, `Services/Pricing.cs:8`). Saved by `Discount` (`Controllers/AdminProductsController.cs:238-252`). `RemoveDiscount` clears it; for a removed product it answers 404 (`Controllers/AdminProductsController.cs:255-264`). The database repeats the 1–90 rule (`Data/ShopDbContext.cs:58-59`).

**Where it is**

- `Controllers/AdminProductsController.cs:15-16`, `28-43`, `49-73`, `89-148`, `151-202`, `206-221`, `225-264`, `267-356`
- `ViewModels/AdminViewModels.cs:9-104`
- `Services/Pricing.cs:8-18`
- `Views/AdminProducts/Index.cshtml`, `Views/AdminProducts/Form.cshtml`, `Views/AdminProducts/Discount.cshtml`

**Requirement it satisfies**

Admin role and product management; invalid price / negative stock rejected; hide and remove products; discounts; stock replenishment; validation.

**Questions you may be asked**

- **Q: What is the difference between hide and remove?** A: Hide is temporary and one click reverses it. Remove is a soft delete: gone from the shop and from carts, but the row stays for old orders. It can be restored.
- **Q: Why not a real DELETE?** A: The foreign key from order items is Restrict, and order history must stay correct.
- **Q: The admin edits stock while a customer buys. Who wins?** A: The customer's purchase is never overwritten. The admin's save fails with a message and the fresh number (compare-and-swap).
- **Q: Why does Restock use `+ amount` and not "set to N"?** A: An increment is safe at any moment. It adds to whatever the stock is right now.
- **Q: How is an uploaded file made safe?** A: Four things: an extension whitelist, a 2 MB limit, a check that the first bytes of the file are the signature of that picture type (a renamed `.exe` is refused), and a random server-side file name. The file is only stored and served as a static picture; the server never runs it.
- **Q: Two admins create a product with the same name at the same second. What happens?** A: Both pass the controller check, but the unique index lets only one INSERT through. The other admin sees "Another product already has this name".
- **Q: Where is the 7-day discount rule?** A: `DiscountViewModel.Validate` using `Pricing.MaxDiscountDays = 7`. It is a server-only rule.

**Show it live**

Admin → Products → Manage → Set discount: enter 95% or an end date 10 days away and show the errors. Then set 15% for 3 days and show the crossed-out price in the shop.

### 2.7 Admin: categories, orders, customers, dashboard

**What it does**

The admin manages categories, changes order statuses, looks at customers and their order history, and sees key numbers on a dashboard. The dashboard also tests the AI and PayPal connections and has a switch that simulates an AI outage for the demo.

**How it works**

1. **Categories** (`Controllers/AdminCategoriesController.cs`): create and edit with a unique name (lines 27-38, 48-63). Delete is refused when the category still has products, including removed ones (lines 70-74), and when the shop has only 4 categories left (lines 75-79).
2. **Orders** (`Controllers/AdminOrdersController.cs`): list with a status filter (lines 25-34) and details (lines 36-44). The details page offers only the statuses that come **after** the current one (line 42).
3. **Status rules** (lines 47-86): the admin may choose only Pending, Processing, Shipped or Delivered (lines 14-15). The admin cannot set "Cancelled". A cancelled order can never change again (lines 57-61). An order only moves forward: Pending → Processing → Shipped → Delivered. Steps may be skipped; going back, or choosing the same status again, is refused (lines 63-68). The change is a conditional UPDATE that writes only if the order is still in an earlier status (lines 71-82). So a customer cancellation at the same moment wins, and two admins cannot overwrite each other.
4. **Customers** (`Controllers/AdminCustomersController.cs`): search by name or e-mail, with order count and total spent on paid orders (lines 16-28). Details show the customer's orders (lines 30-40). It is read-only.
5. **Dashboard** (`Controllers/AdminController.cs:28-50`): visible and hidden products, out of stock, customers, orders, pending orders, revenue of paid orders, how many orders were paid by card and by PayPal, the low-stock list (5 units or fewer, top 8), which PayPal version is running, and the AI status (the models in the order they are tried, key configured or not).
6. **"Simulate AI failure"** (`Controllers/AdminController.cs:53-61`): flips a flag in the singleton `AiFailureSwitch` (`Services/AiOptions.cs:30-33`, registered in `Program.cs:103`). While it is on, every AI call throws at once (`Services/AiAssistantService.cs:70-71`) and the chat shows an error with status 503. The flag is in memory, so a restart turns it off. The same effect can be set in configuration with `Ai:SimulateFailure` (`appsettings.json:13`).
7. **"Test AI connection"** (`Controllers/AdminController.cs:104-125`): sends one real question from the server through `AiAssistantService` and shows the result on the dashboard: the AI's answer, which model gave it and the time it took, or the status code, the last model tried and the provider's own error text (wrong key, unknown model, rate limit, model busy). If a fallback model answered, the message says so.
8. **"Test PayPal connection"** (`Controllers/AdminController.cs:64-70`): asks PayPal for an access token, so the keys can be checked without buying anything. Without keys it says that the demo wallet is running.

**Where it is**

- `Controllers/AdminCategoriesController.cs:15-84`
- `Controllers/AdminOrdersController.cs:14-86`
- `Controllers/AdminCustomersController.cs:16-40`
- `Controllers/AdminController.cs:28-125`
- `ViewModels/AdminViewModels.cs:106-146`
- `Views/Admin/Index.cshtml`, `Views/AdminCategories/*.cshtml`, `Views/AdminOrders/*.cshtml`, `Views/AdminCustomers/*.cshtml`

**Requirement it satisfies**

Admin role; categories (at least 4 are always kept); order management; customers and their history; a way to demonstrate the AI failure case.

**Questions you may be asked**

- **Q: Can the admin delete a category that has products?** A: No. The controller refuses, and the database would refuse too (Restrict).
- **Q: Why can the shop not go below 4 categories?** A: The course requires at least 4. The code enforces it (`Controllers/AdminCategoriesController.cs:75`).
- **Q: Can the admin cancel an order?** A: No. Only the customer can cancel, because cancelling also restores stock and gives the money back. The admin moves the order forward through the four delivery statuses.
- **Q: Admin sets "Shipped" at the same second the customer cancels. What happens?** A: The admin UPDATE changes the row only if the order is still in an earlier delivery status. If the cancel came first, 0 rows change and the admin sees a message.
- **Q: Can the admin move a delivered order back to Pending?** A: No. The page offers only later statuses, the controller refuses a status that is not later than the current one, and the UPDATE has the same condition. Delivered and Cancelled are final.
- **Q: How does the failure switch work without changing code?** A: One shared object with a boolean. The admin action flips it. The AI service reads it before each call.
- **Q: How is revenue calculated?** A: Sum of `Total` of orders whose payment status is "Paid" (`Controllers/AdminController.cs:39`).

**Show it live**

Admin → Orders → open a Pending order → set "Processing": the list now offers only Shipped and Delivered. On the dashboard click "Test AI connection" and show the answer. Then click "Simulate AI failure", ask Nova a question, and show the error in the chat while the shop still works. Switch it off again.

### 2.8 The AI shopping assistant, end to end

**What it does**

The chat widget "Nova" answers questions about our products. The browser sends the question to our MVC server. The server adds product data from the database and calls an external AI API. The server then checks the AI's answer against the database and returns at most 3 products with database values. If the AI fails, the chat shows an error and the rest of the shop keeps working.

**Status of the real connection.** The shop talks to Google Gemini through its OpenAI-compatible address (`appsettings.json:6-8`). It was tested with a real key on 27 December 2026: English, Hebrew and Russian questions were answered in about one second each, and the dashboard test answered in half a second. The API key is personal and is not part of the project: each student sets their own with user-secrets (see "Where the key lives" below). Until a key is set, the chat answers 503 "not configured". After setting it, restart the shop and press **Test AI connection** on the admin dashboard: it makes one real call and shows the answer or the provider's exact error. Do this once on the PC you will use at the defense.

**Which model, and what happens when it is busy.** The main model is `gemini-3.5-flash-lite`, Google's small and fast model. Two more are listed as fallbacks: `gemini-3.6-flash` and `gemini-flash-latest` (Google's alias for its newest Flash model). On the test day the bigger Flash models answered "This model is currently experiencing high demand" (status 503) or did not answer at all for 20 seconds, while the small one answered at once. That is why the small one is first, and why there is a fallback list at all. The answers of a small model are safe to show because our server checks every product, price and budget itself (step 11).

**How it works**

1. **Browser → our server.** `wwwroot/js/chat.js:143` sends `POST /Chat/Ask` with the JSON body `{"message": "..."}` and the anti-forgery header. The URL comes from `Views/Shared/_ChatWidget.cshtml`. The browser knows no AI address and no key.
2. **Input check.** `ChatController.Ask` (`Controllers/ChatController.cs:43`) trims the message. Empty → 400. Longer than 500 characters → 400 (lines 45-49).
3. **History.** The earlier turns are read from the session (line 51). For a logged-in customer the server also reads the names of the products they bought (lines 55-56, topic 2.11).
4. **Catalog context.** `CatalogService.GetRelevantForAiAsync` loads the visible products, gives each a simple relevance score and keeps the best 60 (`Services/CatalogService.cs:131-159`). With 28 visible products the AI gets all of them. Hidden and removed products are never sent. The price sent is the effective (discounted) price.
5. **Guards.** `AiAssistantService.AskAsync` (`Services/AiAssistantService.cs:67`) throws at once if the failure switch is on or the key is missing (lines 70-73).
6. **Server → AI** (still `Services/AiAssistantService.cs`). It builds the messages: the system prompt, the history, then one user message with `CATALOG:` + JSON + `PREVIOUS PURCHASES:` + the names or "none" + `CUSTOMER QUESTION:` + the answer language (lines 75-90). The **language** is chosen by our server from the letters the customer typed (`AnswerLanguage`, lines 122-128): Hebrew, Arabic or Russian letters mean that language, anything else means English. Left alone, a small model saw "shekels" and answered an English question in Hebrew. `SendAsync` (lines 169-211) builds the body: the model name, temperature 0.2 and two optional settings, `response_format = json_object` and `reasoning_effort = low` (lines 172-183). It is sent as `POST chat/completions` to the base URL, with the key in the header `Authorization: Bearer ...` (lines 185-190). If the provider refuses the optional settings with status 400, the same question is sent once more without them (lines 137-142). This is the OpenAI-compatible format, so Gemini, Groq or a local Ollama all work.
7. **The prompt** (`Services/AiAssistantService.cs:47-65`) tells the AI: use only the catalog, never invent products or prices, recommend at most 3 in-stock products that meet every requirement, say "unavailable" for a missing specification, use the previous purchases when the customer asks for something that suits them, write in the language named after the question, and reply only with JSON.
8. **Expected answer:**

```json
{"answer": "text for the customer",
 "mode": "recommend",
 "productIds": [12, 7]}
```

9. **Errors and fallback models.** Each try with one model has its own time limit of 15 seconds (`appsettings.json:10`, `Services/AiAssistantService.cs:193-194`); no answer in that time → 504 (lines 200-204). Unreachable → 503 (lines 205-210). The AI answered with an error status → 502 (lines 143-158); a rate limit (429), a busy model (503) and a refused key (401 or 403) get their own text. **Fallback** (lines 94-117): the models are the main model, then `Ai:FallbackModels` in order, then the main model once more, because a busy moment is often short. If a model is busy (429, 503 or another 5xx), retired (404), too slow, or returns text we cannot parse, the same question goes to the next model (`TryNextModel`, line 156). A wrong key (401, 403) or a rejected request (400) stops at once, because another model would fail the same way. The customer never waits more than 40 seconds in total (`Ai:TotalTimeoutSeconds`, lines 100-103). If every model fails, the last error is returned. The provider's own error text goes to the server log and to the admin's "Test AI connection" result; the customer never sees it, and the key is masked in it (`ProviderError`, lines 214-230).
10. **Parsing.** `ParseAnswer` reads `choices[0].message.content`, removes a Markdown code fence if present, and deserialises it into `AiAnswer` (`Services/AiAssistantService.cs:232-251`, `Services/AiAssistantService.cs:16-24`). Not valid JSON or an empty answer → the next model is tried; if none gives a readable answer → 502.
11. **Validation of the AI's answer** (`Controllers/ChatController.cs:71-110`), step by step:

- The mode is normalised. Unknown values become `none` (lines 73-74).
- Duplicate ids are removed (line 77).
- The ids are looked up among **visible** products in the database (lines 80-83). An invented, hidden or removed id is simply not found.
- Out-of-stock products are dropped (line 91). One exception: in a compare/info question, a product the customer named in their own message may be shown, marked "Out of stock". "Named" is strict (`CatalogService.MentionsProduct`, `Services/CatalogService.cs:178-195`): the model code ("A37"), or two words of the name with one distinctive word ("Razer Viper"), or the brand with a model number of three digits or more ("ASUS 5060"). The storage sizes 128, 256 and 512 are not model numbers. The brand alone, or generic words such as "Galaxy", "Pro" or "mouse", do not count.
- A budget is enforced by the server (lines 88-89). `ParseBudget` extracts it from the customer's message (line 71).
- At most 3 products are kept (line 90).
- If nothing is left, the reply is replaced by "could not find suitable products" (lines 97-100). If some were removed, a note is added (lines 101-105). These texts are written by our server, not by the AI. They exist in English and in Hebrew and follow the language of the question (line 94).
- **Price check of the AI's own sentence** (lines 107-118). `CatalogService.UnverifiedPrices` (`Services/CatalogService.cs:210-238`) finds every amount of money in the text (₪, NIS, shekels). Each amount must be explained: a current price, an original price or a saving from the catalog, a number the customer wrote, or simple arithmetic on the returned products (their total, the difference between two, what is left of the budget). If one amount cannot be explained, a note is added to the reply ("a price mentioned above could not be confirmed against our catalog") and a warning is logged. The AI's text is not rewritten.

12. **Response.** Every field of every product (name, price, discount, stock, image, specifications, link) is taken from the database row, not from the AI (`Controllers/ChatController.cs:125-147`). JSON goes back with status 200 (`Controllers/ChatController.cs:154`).
13. **Browser.** `chat.js` shows the reply with `textContent`, so AI text can never run as HTML or script (`wwwroot/js/chat.js:45-53`); `dir = 'auto'` (line 48) shows a Hebrew or Arabic message right-to-left. It draws the product cards (lines 71-118). "Add to cart" asks for confirmation first and then calls `/Cart/AddJson` (lines 100-111).
14. **On an error** the catch block returns `{ "error": "..." }` with the status code (`Controllers/ChatController.cs:64-69`). `wwwroot/js/chat.js:150-154` shows the message and the code in the chat. No other page is affected.

**Budget parsing** (`Services/CatalogService.cs:253-289`): a regular expression looks for a limit word ("under", "below", "up to", "max", "budget", also Hebrew words) followed by a number. A number with a currency sign (₪, NIS, shekels) is always a budget. A plain number counts only if it is at least 50 and is not followed by a unit word ("under 1.5 kg" and "16 GB" are not budgets). "5k" means 5000.

**Where the key lives.** `AiOptions` is filled from the `Ai` section of the configuration (`Program.cs:102`, `Services/AiOptions.cs:4-27`). The key is meant to be stored with **user-secrets**: a small file in the Windows user profile, outside the project folder, so it can never be committed to git. The project has a `UserSecretsId` (`AiShop.csproj:8`). User-secrets are loaded only in the Development environment. Each student does this once on their own PC (the file is per Windows user and is not copied with the project). Set it from the `AiShop` folder, then restart the shop and press "Test AI connection" on the admin dashboard:

```
dotnet user-secrets set "Ai:ApiKey" "<your key>"
```

The key is used in exactly one place, on the server (`Services/AiAssistantService.cs:189-190`). It is never written into a view, a script or a JSON response.

**Chat history** (bonus): the last 8 turns (16 messages) are kept in the session (`Controllers/ChatController.cs:18-20`, `150-152`, `169-181`). `GET /Chat/History` returns them when the widget opens (`wwwroot/js/chat.js:121-129`). `POST /Chat/Clear` removes them and answers 204.

**Where it is**

- `Controllers/ChatController.cs:16-182`
- `Services/AiAssistantService.cs:11-24`, `47-65`, `67-230`, `232-265`
- `Services/AiOptions.cs:4-50`
- `Services/CatalogService.cs:131-242`, `253-289`
- `ViewModels/ChatViewModels.cs:4-37`
- `Program.cs:102-109`
- `appsettings.json:5-14`
- `wwwroot/js/chat.js:6-164`
- `Views/Shared/_ChatWidget.cshtml`

**Requirement it satisfies**

Mandatory AI assistant: browser talks only to the MVC server; server calls an external AI API; every returned product id is validated against the database; at most 3 products with database values; errors are reported without breaking the shop; the API key stays on the server.

**Questions you may be asked**

- **Q: Prove that the browser does not call the AI directly.** A: Open DevTools → Network. The only request is `POST /Chat/Ask` to localhost. `chat.js` contains no AI URL and no key.
- **Q: What if the AI invents a product id?** A: The id is not found among visible products in the database, so it is dropped (`Controllers/ChatController.cs:80-88`).
- **Q: What if the AI states a wrong price?** A: Two protections. The product cards always show database values. And the server compares every amount of money in the AI's sentence with the catalog; an amount it cannot explain gets a visible note and a log warning (`Controllers/ChatController.cs:112-123`). Other facts in the free text, such as a battery life, are not checked by the server; the prompt tells the AI to use only the catalog.
- **Q: The customer says "under ₪2,000" and the AI returns an iPhone for ₪5,899. What happens?** A: The server parsed the budget itself and removes that product.
- **Q: What happens when the AI is down?** A: First the server tries the fallback models, then the main model once more. If none answers, `AiUnavailableException` → JSON error with 503 (or 502/504). Only the chat shows an error.
- **Q: Why three models and not one?** A: A free AI service is sometimes overloaded. On our test day two of Google's models answered 503 "high demand" while the third answered in a second. The server tries them in order, each with a 15-second limit, 40 seconds in total. A wrong key is not retried.
- **Q: Why is the main model a small one?** A: Speed: about one second per answer. Quality is protected by the server, not by the model: product ids, stock, budget and prices are all checked against the database before anything is shown.
- **Q: How does the assistant know which language to answer in?** A: Our server decides from the alphabet of the question and writes it into the request (`Services/AiAssistantService.cs:122-128`). It is a simple rule: Hebrew, Arabic and Russian are recognised, everything else is answered in English.
- **Q: Why temperature 0.2 and `json_object`?** A: Low temperature gives stable, factual answers. `json_object` asks the model to return JSON that we can parse. `reasoning_effort = low` keeps a model that "thinks" first fast enough for a chat. The last two are optional: if a provider refuses them, the server sends the question again without them.
- **Q: How do you know the key and the model name work?** A: Admin dashboard → "Test AI connection". It makes one real call from the server and shows the answer, or the provider's error.

**Show it live**

Open DevTools → Network. Ask "Phone under ₪2,000 with a good battery" (it is also a button in the chat). Click the `Ask` request: method POST, request JSON `{"message": ...}`, response JSON with `reply` and `products`, status 200. The phones that fit are Samsung Galaxy A37 5G and Samsung Galaxy A17 5G.

### 2.9 HTTP: status codes, JSON, PRG, error pages

**What it does**

The site uses HTTP the way it is meant to be used: GET reads, POST changes, each answer has the right status code, JavaScript talks JSON, and a successful POST is followed by a redirect.

**How it works**

Status codes used:

| Code | Meaning | Where |
|---|---|---|
| 200 OK | Page or JSON returned | `Controllers/ChatController.cs:154`, `Controllers/CartController.cs:37` |
| 204 No Content | Chat history cleared | `Controllers/ChatController.cs:166` |
| 302 Found | Redirect after a POST; redirect to login or access-denied | `Controllers/CheckoutController.cs:138`, `Program.cs:33-35` |
| 307 Temporary Redirect | HTTP → HTTPS (framework default of `UseHttpsRedirection`) | `Program.cs:138` |
| 400 Bad Request | Empty or too long chat message; quantity above stock; invalid JSON; missing anti-forgery token | `Controllers/ChatController.cs:47-49`, `Controllers/CartController.cs:34-36`, `47`, `63`, `Controllers/CheckoutController.cs:89` |
| 403 Forbidden | Wrong role, or another customer's order | `Controllers/AccountController.cs:123`, `Controllers/OrdersController.cs:38` |
| 404 Not Found | Unknown URL, unknown or hidden product, unknown order | `Controllers/ProductsController.cs:52`, `Controllers/OrdersController.cs:37`, `Controllers/CheckoutController.cs:56`, `260` |
| 502 Bad Gateway | The AI answered with an error (busy, rate limit, refused key) or with unreadable JSON, also after the fallback models | `Services/AiAssistantService.cs:157`, `248` |
| 503 Service Unavailable | AI unreachable, not configured, or failure simulated | `Services/AiAssistantService.cs:71`, `73`, `208` |
| 504 Gateway Timeout | No model answered within its 15-second limit | `Services/AiAssistantService.cs:202` |

502, 503 and 504 are the correct codes because our server acts as a gateway to another server.

JSON endpoints:

| Endpoint | Method | Body | Answer |
|---|---|---|---|
| `/Chat/Ask` | POST | `{message}` | 200 `{reply, mode, products, ignoredIds, canAddToCart}` or an error `{error}` |
| `/Chat/History` | GET | – | 200, a list of `{role, content}` |
| `/Chat/Clear` | POST | – | 204 |
| `/Cart/AddJson` | POST | `{productId, quantity}` | 200 or 400 `{ok, message, count}` |
| `/Cart/UpdateJson` | POST | `{productId, quantity}` | 200 or 400 with quantity and totals |
| `/Cart/Count` | GET | – | 200 `{count}` |

`[FromBody]` tells MVC to read the JSON body into a C# object (`Controllers/ChatController.cs:43`, `Controllers/CartController.cs:31`). MVC writes JSON with camelCase names, so `EffectivePrice` in C# is `effectivePrice` in JavaScript (`wwwroot/js/chat.js:90`). `postJson` returns `{ok, status, data}` and turns a network failure into status 0 (`wwwroot/js/site.js:12-30`).

**PRG (Post/Redirect/Get).** After a successful POST the server does not return a page. It returns a redirect to a GET page. Pressing F5 then repeats only the harmless GET. Examples: `Controllers/CheckoutController.cs:138`, `Controllers/CartController.cs:25-26`, `Controllers/AdminProductsController.cs:72`.

**TempData** carries a one-time message across that redirect ("Added to your cart", "Payment approved"). It is written before the redirect (for example `Controllers/CheckoutController.cs:131-134`) and shown once by `Views/Shared/_Alerts.cshtml` under the keys `Success`, `Error` and `Info`.

**Error pages.**

1. `UseStatusCodePagesWithReExecute("/Home/Status/{0}")` (`Program.cs:129`): when a response has an error status and no body, the pipeline runs `HomeController.Status` and shows a friendly page with the same status code (`Controllers/HomeController.cs:36-48`, `Views/Home/Status.cshtml`).
2. JSON errors already have a body, so they are not replaced.
3. Unhandled exceptions go to `/Home/Error` outside Development (`Program.cs:126`, `Controllers/HomeController.cs:50-54`). In Development (our demo) the developer exception page is shown instead.
4. A start-up without SQL Server logs a clear message (`Data/DbSeeder.cs:22-27`).

**Where it is**

- `Program.cs:124-129`, `138`
- `Controllers/HomeController.cs:36-54`
- `wwwroot/js/site.js:12-30`
- `Views/Shared/_Alerts.cshtml`, `Views/Home/Status.cshtml`, `Views/Home/Error.cshtml`
- the references in the two tables above

**Requirement it satisfies**

JSON; correct HTTP status codes; meaningful error messages.

**Questions you may be asked**

- **Q: Why 400 and not 200 with an error text when the quantity is too high?** A: The status code is part of the answer. Scripts and tools decide by the code. 400 means "your request was wrong".
- **Q: Why 503 and not 500 when the AI is down?** A: 500 means "our code crashed". Our code is fine; a service we depend on is unavailable.
- **Q: What is PRG and what problem does it solve?** A: Post/Redirect/Get. Without it, F5 after a POST would send the form again.
- **Q: Where is TempData stored?** A: By default in a cookie, for one redirect only.
- **Q: What does the user see for a wrong URL?** A: A friendly page with status 404, produced by `HomeController.Status`.
- **Q: What is the difference between GET and POST in your project?** A: GET only reads and has no anti-forgery token. POST changes data and always needs the token.

**Show it live**

Open `/Products/Details/99999`: friendly page, status 404 in the Network tab. Then clear the chat and show the `Clear` request with status 204.

### 2.10 Email notifications

**What it does**

The shop writes an email in four cases:

| When | What the email says | Called from |
|---|---|---|
| A customer signs up | Welcome | `Controllers/AccountController.cs:106` |
| An order is paid, by card or by PayPal | The order is confirmed, with its items and total | `Controllers/CheckoutController.cs:135`, `195` |
| The admin changes the status of an order | It is being prepared, is on its way or was delivered | `Controllers/AdminOrdersController.cs:83` |
| A customer cancels an order | The order is cancelled and the payment refunded | `Controllers/OrdersController.cs:50` |

Terms:

- **SMTP** is the protocol that hands an email to a mail server.
- A **background service** is code that runs inside our server next to the web requests.
- An **.eml file** is one saved email. Mail programs can open it.

**How it works**

1. The controller calls `ShopEmails` (`Services/ShopEmails.cs:14-108`) after the order is saved. It reads the order from the database and writes the email as HTML and as plain text.
2. `ShopEmails` puts the email in a queue and returns at once (`Queue`, `Services/EmailSender.cs:40-43`). The customer does not wait for the mail server.
3. `EmailSender` is a background service (`Program.cs:95-99`). It takes one email at a time from the queue (`Services/EmailSender.cs:45-51`) and sends it over SMTP with TLS, with a limit of 20 seconds (`Services/EmailSender.cs:95-107`).
4. **A dead mail server never stops an order.** The order is saved before the email is written, and every mail problem is caught and logged (`Services/ShopEmails.cs:56-67`, `Services/EmailSender.cs:82-87`).
5. **Not every email is sent.** Without a mail account, or when the address is a demo address such as `example.com`, the email is saved as an `.eml` file in `App_Data/outbox` (`Services/EmailSender.cs:54-62`, `109-116`). An email that fails is saved there too. The folder is outside `wwwroot`, so the site never serves it. The confirmation page tells the customer about an email only when one is really being sent (`Views/Checkout/Confirmation.cshtml`).
6. A repeated payment request finds the finished order (`AlreadyProcessed`) and does not write a second email (`Controllers/CheckoutController.cs:131-136`).
7. The mail account and its password are kept in user-secrets, like the AI key. In `appsettings.json` they are empty. How to set them is in `README.md`, section "Email (SMTP)".
8. **Admin → Email** (`Controllers/AdminController.cs:73-98`) shows whether an account is set, the last 50 emails with the result Sent, Saved or Failed, and each email as the customer sees it. "Send test email" sends one at once and shows the exact problem if it fails.

**Where it is**

- `Services/EmailSender.cs` (queue, sending, saving), `Services/ShopEmails.cs` (the texts), `Services/SmtpOptions.cs` (the settings)
- `Controllers/AdminController.cs:73-98`, `Views/Admin/Email.cshtml`
- `Program.cs:95-99`, the section `Smtp` in `appsettings.json`

**Who explains what**

- **Student B** owns this topic: the queue, SMTP, the secrets and the admin page.
- **Student A** says one sentence at checkout and at cancelling: the order is saved first, and the email goes into a queue.

**Requirement it satisfies**

Bonus: email notifications.

**Questions you may be asked**

- **Q: The mail server is down. What happens to the order?** A: Nothing. The order is already saved and the customer sees the confirmation page. The email is marked Failed on the admin page and saved as a file. It is not sent again by itself.
- **Q: Did a real email arrive?** A: Sending was tested with a local test mail server. Then one test email was sent through Gmail from the admin page on 31 December 2026, and it arrived. To show it live, press "Send test email".
- **Q: Why does a demo customer get no email?** A: Those addresses end in `example.com`, where no mailbox exists. The email is saved, and you can open it in Admin → Email.
- **Q: Where is the mail password?** A: In user-secrets on the server PC. It is not in the project files, and the admin page shows only "Set" or "Not set".
- **Q: What is lost when the server restarts?** A: The emails still waiting in the queue and the list on the admin page. Both are in memory. The saved files stay.

**Show it live**

As a customer buy one product and cancel it. As admin open the gear menu → Email: both emails are in the list. Click one to see it as the customer does.

### 2.11 Personal recommendations

**What it does**

A customer who has orders sees a row "Picked for you" on the home page, with up to four products and one line under each that says why. The assistant can also answer a question such as "What goes well with my past orders?".

**How it works**

1. `HomeController.Index` asks for the row only when the visitor has the Customer role (`Controllers/HomeController.cs:28`). A guest, an admin and a customer without a paid order get no row (`Services/RecommendationService.cs:36`).
2. **First signal: other customers.** The query finds customers who bought one of my products, and what else they bought (`Services/RecommendationService.cs:40-43`).
3. **Second signal: the category.** A product from a category I already bought in also counts (`Services/RecommendationService.cs:51`).
4. **Left out:** what I already bought, hidden and removed products, and products that are sold out (`Services/RecommendationService.cs:46`).
5. **Points:** 3 for every other customer, 1 for the same category (`Services/RecommendationService.cs:56`). With equal points a product with a real photo comes first, then the best seller. At most two products of one category, four in all (`Services/RecommendationService.cs:62-65`).
6. The reason is made from the same data: "Also bought by customers with ..." or "Because you bought ..." (`Services/RecommendationService.cs:53-55`).
7. **The assistant.** `ChatController` reads the names of up to 10 different products that the customer bought (`Controllers/ChatController.cs:55-56`, `Services/RecommendationService.cs:28-30`). They are added to the question under `PREVIOUS PURCHASES` (`Services/AiAssistantService.cs:89`), and the prompt says how to use them (`Services/AiAssistantService.cs:57-59`).

**What the AI service gets about a customer:** the names of the products they bought, and nothing else that the shop knows about them. No name, address, e-mail, price paid or date. What the customer types into the chat is sent too, as before.

**Where it is**

- `Services/RecommendationService.cs`
- `Controllers/HomeController.cs:22-30`, `Views/Home/Index.cshtml`
- `Controllers/ChatController.cs:55-56`, `Services/AiAssistantService.cs:57-59`, `89`

**Requirement it satisfies**

Bonus: personal recommendations based on earlier orders.

**Questions you may be asked**

- **Q: Does the AI choose the products of "Picked for you"?** A: No. It is a database query and a simple count of points in our own code. It works without internet and without an AI key. The AI is used only in the chat.
- **Q: Why do you see these four?** A: The line under each product says it. In the demo data they are mostly products of other customers who also bought the AirPods.
- **Q: Is it a problem to send purchases to an AI service?** A: We send product names only, and only for the customer who asks. The service does not learn from us who that is. A real shop would also mention it in its privacy policy.
- **Q: What does a new customer see?** A: Nothing extra. Without orders there is no personal signal, so we do not pretend to have one. The assistant is told that there are no previous purchases, and it should ask what they are looking for.
- **Q: Would this work with a million orders?** A: Not like this. The pairs are read for every visit to the home page. A large shop would calculate them in advance and store the result.

**Show it live**

Open the home page as a guest: no row. Log in as the demo customer Noa and scroll to "Picked for you". Then ask the assistant "What goes well with my past orders?".

## Part 3 – Defense day

### 3.1 Before you start

1. SQL Server Express is running. The site starts and the home page shows 28 products. If it shows 12, the database was made with an earlier version of the project: show more products in Admin → Products → Hidden, or recreate the database.
2. The pages, the ribbon, the test cards and the PayPal demo wallet need no internet. Internet is needed for the AI assistant, for PayPal if you set its keys, and for email if you set a mail account.
3. An AI key is set with user-secrets on the PC used for the demo, and "Test AI connection" on the admin dashboard shows an answer. If not, be ready to say so and to show the error path and the code.
4. Check the discounts. The three seeded discounts end at 23:59 on the 5th day after the database was created, or after the first start with the new catalog. Admin → Products shows the dates. If they have expired, set new ones: Manage → Set discount.
5. Two browsers are ready (one normal, one private window) with DevTools open on the Network tab. Use Chrome or Edge, and scroll once through the home page to see that the ribbon runs smoothly.
6. PayPal: decide what you show. Without keys it is the demo wallet. Say that first.
7. Email: decide what you show. Without a mail account every email is saved, and Admin → Email shows it. With an account press "Send test email" once before the defense.
8. The demo account logins are in `README.md`.

### 3.2 Live demo script

1. **A – Home page.** Show the product count. Explain: it is `CountAsync` on visible products (`Controllers/HomeController.cs:26`).
2. **B – Admin adds a product.** Log in as admin. Products → new product. First enter price 0 and stock −1: show the errors. Then save a valid product.
3. **A – Count changes.** Reload the home page: the count is one higher. B hides the product: the count goes back. Then B opens Admin → Products and shows that 46 seeded products are stored.
4. **A – Catalog.** Search `oled`, filter Smartphones with max price 2000 and sort by price: Galaxy A17, then Galaxy A37. Then remove the filters, tick "On sale" and show the crossed-out prices.
5. **A – Ribbon.** Scroll slowly through the home page. Say: no library, the graphics card paints the ribbon, and the scroll position decides how much of it is drawn (`wwwroot/js/ribbon.js`).
6. **A – Out of stock.** Open Razer Blade 14: "Out of stock", no buy buttons. B restocks it with 1 unit (Manage → Add stock); A reloads the page and can buy it. B sets the stock back to 0 in Edit.
7. **B – AI chat.** With the Network tab open ask "Phone under ₪2,000 with a good battery". Click the `Ask` request. Show POST, the request JSON, the response JSON, status 200. Say the flow in one sentence: browser → `ChatController` → database products → `AiAssistantService` → AI API → ids validated → database values back.
8. **B – Compare and missing data.** Ask "Compare Galaxy A37 and Galaxy A17". Then ask how much the iPhone 18 Pro Max weighs: our data has no weight for it, so the answer should say the information is unavailable.
9. **B – AI failure.** Admin dashboard → "Simulate AI failure". Ask again: error in the chat, status 503. A shows that the catalog and the cart still work. B switches it off.
10. **A – Guest cart and merge.** In the private window, as a guest, add two products. Show the `FreeMarket.Session` cookie. Log in as a customer: the cart is still there.
11. **A – Quantity as JSON.** On the cart page press "+" past the stock: `UpdateJson` answers 400 with a message.
12. **A – Declined payment.** At checkout click the test card ending `0002` and pay: declined. Show that the product stock did not change. Point at the card picture that fills in and turns over.
13. **A – Successful payment and idempotency.** Click `4242 4242 4242 4242` and pay. Press F5. Press Back and submit again. Same order number each time; stock reduced once.
14. **A – PayPal and cancel.** Buy one unit with PayPal and approve it. The order says PayPal and Paid. Cancel it: Refunded, and the stock is back.
15. **B – Stale stock form.** Admin opens Edit for a product. In the other browser the customer buys one unit. Admin changes the stock and saves: "The stock changed while you were editing".
16. **B – Security.** As a customer open `/Admin` → access denied (403). Open another customer's order id → access denied. Open a wrong URL → 404 page.
17. **B – Cookies and HTTPS.** DevTools → Application → Cookies: show `FreeMarket.Auth` and `FreeMarket.Session` with HttpOnly and Secure. Type `http://localhost:5243`: redirected to HTTPS.
18. **A – Database.** Show the tables. `Users.PasswordHash` is a hash. `Orders` has `CheckoutId`, `PaymentMethod` and `PaymentReference`, and no card columns.
19. **B – Email.** As admin open the gear menu → Email. The confirmation and the cancellation from step 14 are in the list. Open one. Say: it was written after the order was saved, and sent or saved in the background.
20. **A – Reviews.** Log in as the demo customer Noa. Open Apple AirPods Pro 2 → Reviews, change the stars and save. Open a product that Noa did not buy: no form. Say that the first reviews are demo data.
21. **B – Personal recommendations.** On Noa's home page show "Picked for you" and the reason under each product. Ask the assistant "What goes well with my past orders?" and say what is sent: product names only.

### 3.3 Trap questions with honest answers

1. **Why `EnsureCreated` and not migrations?** It creates the whole database in one step with no commands, which is ideal for a demo. It cannot upgrade an existing database. For a real shop we would switch to migrations. There are no migrations in the project. Three upgrades are written by hand: at start-up the unique product-name index, the two payment columns and the `Reviews` table are added if they are missing (`Data/DbSeeder.cs:29-55`). The new product list is added to an older database once (`Data/DbSeeder.cs:179-194`).
2. **Why is the guest cart in the session?** A guest has no account to attach rows to. The session is simple. The limit: it is in server memory, so it is lost on restart and it would not work with several servers.
3. **Two people buy the last item. Exactly what happens?** One conditional `UPDATE ... WHERE StockQuantity >= qty` per buyer, inside a transaction. The first changes one row. The second changes zero rows, rolls back and gets a clear message. The CHECK constraint `StockQuantity >= 0` is the last defence.
4. **I double-click "Pay". Two orders?** No. The button is disabled by JavaScript. If JavaScript is bypassed, the server finds the existing order by `CheckoutId`. If both requests run in parallel, the second one waits for the stock rows, then looks for the order again and stops before it charges. The unique index is the last defence.
5. **Is the payment real? What do you store about the card?** It is a sandbox. Seven test cards have a fixed result each, and every other card number is refused, also a real one. We store nothing about the card: no number, no expiry, no CVV, no cardholder name. The order stores "Card" or "PayPal", a transaction id, and "Paid" or "Refunded".
6. **Is PayPal really connected?** Not yet. The code for PayPal's sandbox is complete, but no keys are set, so the demo wallet runs. It was tested with a local stand-in for PayPal's server, not with PayPal itself. If you set keys before the defense, press "Test PayPal connection" and buy one product, then say what you saw.
7. **What if the AI invents a product or a price?** An invented id is not in the database, so it is dropped. Product cards show only database values. In the AI's sentence every amount of money is compared with the catalog, and an amount that cannot be explained gets a visible note. Other facts in the sentence are not checked; that is a known limit.
8. **Where is the API key? Can I find it in the browser?** It is in user-secrets on the server PC and is read through configuration. It is sent only in the server's request to the AI. It is in no view, no script and no response. `appsettings.json` contains an empty value.
9. **Did you test with the real AI service?** Yes. With a real Gemini key, English, Hebrew and Russian questions were answered in about a second, and the server removed an over-budget phone that the AI had suggested. Answer truthfully for your own PC too: the real call works only after you set your own key. "Test AI connection" on the dashboard proves it in a few seconds, so do it before the defense and say what you saw. The request and response handling are also checked automatically with a stand-in server that speaks the same format (it can play a busy, a slow and a retired model).
10. **Why HTTPS on localhost? Is HSTS on?** HTTPS is required, makes Secure cookies work and protects the login and payment forms. HSTS is configured for 30 days but is not active in Development or on localhost. The certificate is the local development certificate.
11. **Why do you validate on the client and on the server?** The client check gives fast feedback. Anyone can bypass it with DevTools or a hand-made request. The server check is the real one. The database constraints are a third layer.
12. **Why a soft delete?** Old orders must keep pointing to the product. The foreign key is Restrict, so a real delete would fail anyway.
13. **What happens if the database is recreated while I am logged in?** The cookie is still valid for 7 days, but `OnValidatePrincipal` finds no such user and signs the browser out on the next request.
14. **Why do you send the catalog to the AI on every question? Does it scale?** The AI must only talk about our products, so it needs them in the prompt. We send at most 60, chosen by a simple keyword score. For a large catalog we would need a better search step (for example embeddings) and paging.
15. **Could a customer change a price by editing the page?** No. Prices are never read from the request. The posted "displayed total" is only compared with the server total; a mismatch stops the order.
16. **What is not production-ready?** No migrations. Session and the failure switch are in memory. Payment is a sandbox. No check that an e-mail address belongs to the customer, no password reset or login lock-out. No paging. The product photos belong to their makers, so a public shop would need their permission. Uploaded pictures are checked by their signature, not scanned or re-encoded. In the AI's reply text only the prices are checked, not other facts. The front-end libraries are copied into the project, so updating them is manual.
17. **You need 25 products in 4 categories. Is the requirement met?** Yes. 28 products in 7 categories are on show in the gallery, and every page reads them from the database. 46 are stored: the other 18 are hidden with a flag, not deleted. Open Admin → Products, choose one under Hidden and press "Show in catalog": it is in the shop at once. If you are asked about the pictures: 12 products have the maker's own picture, and 16 have an illustration that we made and that the site marks as an illustration.

### 3.4 Numbers and facts to memorise

Every number below was read from the code.

**Data**

- 9 tables: Roles, Users, Categories, Products, Carts, CartItems, Orders, OrderItems, Reviews (`Data/ShopDbContext.cs:10-18`).
- 2 roles: Admin, Customer (`Models/Role.cs:6-7`).
- 5 seeded users: 1 admin + 4 customers (`Data/DbSeeder.cs:81-85`).
- 7 categories, 46 products: Smartphones 11, Laptops 9, Accessories 7, Headphones 6, Smartwatches 6, Tablets 4, Gaming 3 (`Data/seed-products.json`).
- 28 products on show in 7 categories: Accessories 6, Laptops 5, Smartphones 5, Headphones 4, Gaming 3, Tablets 3, Smartwatches 2. The other 18 are hidden. One product on show is out of stock: Razer Blade 14.
- 12 products have the maker's picture; 34 have our illustration (16 on show, 18 hidden).
- 3 seeded discounts: Galaxy A37 15%, Razer Viper V3 Pro 12%, ASUS TUF Gaming A16 10% (`Data/seed-products.json`, `Data/DbSeeder.cs:168-171`).
- 8 seeded orders, all "Paid" (`Data/DbSeeder.cs:116-125`).
- 7 seeded reviews, all demo data (`Data/DbSeeder.cs:134-143`).
- 5 order statuses: Pending, Processing, Shipped, Delivered, Cancelled (`Models/Order.cs:3-10`).
- 8 unique indexes and 5 CHECK constraints (topic 1.1).

**Limits**

- Max quantity per cart line: 20 (`Services/CartService.cs:17`).
- Discount: 1–90 %, at most 7 days (`ViewModels/AdminViewModels.cs:72`, `Services/Pricing.cs:8`).
- Price: ₪0.01–₪100,000, 2 decimals. Stock: 0–100,000 (`ViewModels/AdminViewModels.cs:26`, `31`).
- Restock: 1–10,000 units per action (`ViewModels/AdminViewModels.cs:102`).
- Product name 3–100, description 10–2000, specifications up to 4000 characters.
- Image upload: up to 2 MB; jpg, jpeg, png, webp, gif (`Controllers/AdminProductsController.cs:15-16`); the first bytes must match the picture type (`Controllers/AdminProductsController.cs:328-343`).
- Minimum number of categories: 4 (`Controllers/AdminCategoriesController.cs:75`).
- Password: 8–64 characters, at least one letter and one digit (`ViewModels/AccountViewModels.cs:43-44`).
- Card: one of 7 test numbers, 15 or 16 digits + Luhn; security code 3 digits (4 for American Express); expiry MM/YY (`Services/PaymentSimulator.cs:24-38`, `ViewModels/CheckoutViewModels.cs:45-63`).
- Search: up to 6 words, text up to 100 characters (`Services/CatalogService.cs:86`, `ViewModels/ProductViewModels.cs:32`).
- Low-stock list: 5 units or fewer, top 8 (`Controllers/AdminController.cs:46-47`).

**Time**

- Auth cookie: 7 days, sliding (`Program.cs:39-40`).
- Session idle timeout: 2 hours (`Program.cs:60`). A checkout waiting for PayPal lives in the same session.
- HSTS max-age: 30 days, not active in Development (`Program.cs:111`, `124-128`).
- AI time limits: 15 seconds for one try with one model, 40 seconds for all tries together (`appsettings.json:10-11`, `Services/AiAssistantService.cs:100-108`, `193-194`). `Program.cs:108` sets a safety net 5 seconds above the total.
- AI models: `gemini-3.5-flash-lite` first, then `gemini-3.6-flash`, then `gemini-flash-latest` (`appsettings.json:7-8`).

**AI**

- Chat message: up to 500 characters (`Controllers/ChatController.cs:19`).
- History: 8 turns = 16 messages (`Controllers/ChatController.cs:20`, `179`).
- Review: 1 to 5 stars, text up to 1,000 characters (`Models/Review.cs:6`), one per customer and product.
- "Picked for you": up to 4 products, at most 2 of one category (`Services/RecommendationService.cs:64-65`). The assistant gets up to 10 names of bought products (`Services/RecommendationService.cs:28`).
- Products sent to the AI: up to 60; description cut at 220 characters (`Services/CatalogService.cs:131`, `Services/AiAssistantService.cs:78`).
- Products shown: at most 3, each with up to 4 specification lines (`Controllers/ChatController.cs:95`, `143`).
- Temperature 0.2; optional `response_format` json_object and `reasoning_effort` low (`Services/AiAssistantService.cs:176`, `180-182`).
- Plain-number budget must be at least 50 (`Services/CatalogService.cs:279`).
- Error codes: 502, 503, 504.

**Email**

- 4 kinds of email: welcome, order confirmed, status changed, order cancelled.
- Queue: up to 500 emails (`Services/EmailSender.cs:23`). The admin page keeps the last 50 (`Services/EmailSender.cs:22`).
- Port 587, TLS, time limit 20 seconds (`Services/SmtpOptions.cs:9`, `16`).

**3D**

- 34 products (16 on show, 18 hidden), 0 model files, 0 libraries, 5 files of our own in `wwwroot/3d/`.
- Up to 110 steps along each ray (`wwwroot/3d/shader.js:81-84`).

**Names and addresses**

- Ports: HTTPS 7243, HTTP 5243 (`Properties/launchSettings.json:8`).
- Database: `FreeMarketDb` on `localhost\SQLEXPRESS` (`appsettings.json:3`).
- Cookies: `FreeMarket.Auth`, `FreeMarket.Session` (`Program.cs:36`, `59`).
- Session keys: `GuestCart`, `ChatHistory`, `PayPal:` + payment id.
- SQL duplicate-key error numbers: 2601 and 2627 (`Services/CheckoutService.cs:157`, `Controllers/AdminProductsController.cs:356`).
- Versions: .NET 8, EF Core 8.0.11 (`AiShop.csproj:4`, `12`).
- Test cards: `4242 4242 4242 4242`, `5555 5555 5555 4444` and `3782 822463 10005` approved; ending `0002` declined; ending `9995` insufficient funds; ending `0127` wrong security code; ending `0119` processing error.
- PayPal sandbox address: `https://api-m.sandbox.paypal.com` (`appsettings.json:15-21`). The live address is refused at start-up.

### 3.5 Loose ends you should know about

Most of the earlier loose ends were fixed in code: orders only move forward, uploads are checked by content and old files are deleted, product names are unique in the database, the two admin gaps are closed, the card number is no longer sent back, the unused code is used or removed, and the pages work without internet. What is left are real limits. None of them breaks a requirement, but an examiner who reads the code can find them. It is better to say them yourself.

- **PayPal's real sandbox was never called.** The code was tested with a local stand-in that speaks PayPal's format. With real keys small differences are possible, so buy and cancel one product before the defense. The bonus also needs the lecturer's approval of the external sandbox.
- **Only one email was sent through Gmail.** It was the test email, and it arrived. The other email tests used a local test mail server. A failed email is saved as a file and is not sent again. The waiting emails are in memory, so a restart loses them.
- **The first 7 reviews are demo data.** The seeder writes them for the demo customers. New reviews can be written only after a paid order. There is no check of the text before it appears; an admin can delete a review afterwards.
- **A PayPal payment waits in the session.** If the server restarts while the customer is on PayPal's page, the checkout is forgotten. Nothing is charged, and the customer pays again (`Controllers/CheckoutController.cs:172-198`).
- **The ribbon and the 3D view need a graphics card.** On a virtual machine or a very slow PC the movement can be slow, and a 3D product stays a normal picture. Check the PC of the defense. The picture that grows from the list into its page works in Chrome and Edge; other browsers simply open the page.
- **16 of the 28 products on show have an illustration, not a photo.** The page says so under the picture. Small details can differ from the real product.
- **The product photos are the makers' pictures.** The site says whose they are (`/Home/PhotoCredits`). That is fine for a course project that runs on localhost, but not a permission to publish them.
- **The real AI call depends on your own key.** The key is not part of the project. Until it is set with user-secrets, the chat answers 503 "not configured". Set it, restart, and press "Test AI connection" on the admin dashboard on the PC you will use. If it reports 404 for every model, the model names in `appsettings.json:7-8` no longer exist: put current ids from Google's model list there.
- **A free AI service can be busy.** On the test day Google's bigger Flash models answered 503 "high demand" for minutes. On another day a comparison question failed three times: two models were busy and the third did not answer in time (504). Since then the server asks the main model once more at the end, and the same question was answered on that last try. The fallback list hides most of this, but if every try fails the chat shows "The AI service is busy right now" (502). That is the correct behaviour, and the shop keeps working. Have the "Simulate AI failure" demo ready so that an outage during the defense looks planned.
- **The answer language is an alphabet rule.** Hebrew, Arabic and Russian letters are recognised; every other question, also French or Spanish, is answered in English. The notes our own server adds to a reply ("Some suggestions were removed...", the price note, "could not find suitable products") exist in English and Hebrew only: under an Arabic or Russian answer they appear in English. Error messages (AI busy, question too long) are always in English.
- **The main model is a small one.** It is fast, but its free text is simpler than a big model's. Facts that the server does not check (a battery life, a weight) depend on the model reading the catalog correctly.
- **A named product can be shown even when it is out of stock.** Recommendations are in-stock only. But if the customer asks about a product by name ("Is the Razer Blade 14 in stock?", "Compare X and Y"), the server shows that product marked "Out of stock" (`Controllers/ChatController.cs:89-94`). This is on purpose: the honest answer to that question is the product with its real stock.
- **"Named" is a word rule, not understanding** (`Services/CatalogService.cs:178-195`). It is strict about brands and generic words, but it can still be wrong at the edges: "Razer mouse" does not count as naming the Razer Viper V3 Pro, and "iPhone 256" counts as naming both iPhones.
- **Only prices are fact-checked in the AI's sentence** (`Services/CatalogService.cs:210-238`). A wrong battery life or screen size in the free text would be shown as written. And for a wrong price the server adds a note; it does not remove the sentence.
- **Uploaded pictures are checked by their first bytes, not fully decoded** (`Controllers/AdminProductsController.cs:328-343`). A file with a correct header and damaged content is accepted; the browser then shows a broken picture. Nothing is executed.
- **Removing a product keeps its uploaded picture**, because the product can be restored. A picture file is deleted only when it is replaced (`Controllers/AdminProductsController.cs:142-144`).
- **A wrong status click cannot be undone.** Orders only move forward, and steps can be skipped (`Controllers/AdminOrdersController.cs:63-68`). An admin who chooses Delivered by mistake cannot go back.
- **After any checkout error the card number must be typed again**, even when the mistake was in another field such as the address (`Controllers/CheckoutController.cs:303-323`). Safer, less convenient.
- **An old database gets the product-name index, the payment columns and the `Reviews` table by a hand-written step, not by migrations** (`Data/DbSeeder.cs:29-55`). We checked that step by hand on an old database: the table was created, and the orders, users and stock stayed as they were. If two active products already share a name, the step logs a warning and the shop runs without the index until one is renamed.
- **Demo passwords are written in the seeder and the README** (`Data/DbSeeder.cs:81-85`). That is normal for a course demo, and the examiner needs them. In the database they are hashed.
- **The front-end libraries are copies inside the project** (`wwwroot/lib/README.md`). They do not update themselves.
- **Framework defaults, not our code.** The names of the anti-forgery and TempData cookies, the 307 of the HTTPS redirect, the redirect-then-403 of cookie authentication and the PBKDF2 details of `PasswordHasher` come from ASP.NET Core. Look at them once in DevTools so you can show them.
