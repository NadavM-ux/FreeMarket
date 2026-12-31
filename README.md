# FreeMarket – AI-Powered Online Shop (2027)

ASP.NET Core MVC (.NET 8) + Entity Framework Core + SQL Server Express + Bootstrap 5 + plain JavaScript (fetch/JSON) + WebGL for the ribbon and the 3D view.

## 1. Run it

Requirements: .NET 8 SDK, SQL Server Express (instance `localhost\SQLEXPRESS`), Visual Studio 2022 (optional).

1. Open `AiShop.sln` in Visual Studio 2022 (or use the command line).
2. Trust the HTTPS development certificate once (Visual Studio asks you automatically):
   `dotnet dev-certs https --trust`
3. Connect the AI assistant. Create a Gemini API key at https://aistudio.google.com/apikey, then store it in
   **user secrets** (a file in your Windows profile: never in the browser, never in the project folder, never in git).
   Run this **in this folder**, with your key between the quotes, then restart the shop:
   ```
   dotnet user-secrets set "Ai:ApiKey" "<your key>"
   ```
   Check it: log in as admin → Dashboard → **Test AI connection**. It sends one real question from the server to
   Gemini and shows the answer and the model that gave it, or the exact error the provider returned (wrong key,
   unknown model, rate limit, model busy).
   Each student needs to do this once on their own PC (user secrets are per Windows user and are not copied with the project).
   Any OpenAI-compatible endpoint works – change `Ai:BaseUrl` / `Ai:Model` in `appsettings.json`:
   | Provider | BaseUrl | Model |
   |---|---|---|
   | Gemini (default) | `https://generativelanguage.googleapis.com/v1beta/openai/` | `gemini-3.5-flash-lite` |
   | Groq (free) | `https://api.groq.com/openai/v1/` | `llama-3.3-70b-versatile` |
   | Ollama (local, no key) | `http://localhost:11434/v1/` | `llama3.1` |
   **Models.** `Ai:Model` (`gemini-3.5-flash-lite`, Google's small fast model: about one second per answer) is asked
   first. If it is busy (429, 503), retired (404), too slow or answers something unreadable, the same question goes
   to the models in `Ai:FallbackModels`, in order (`gemini-3.6-flash`, then `gemini-flash-latest`, Google's alias for
   its newest Flash model), and at the end once more to the main one. A wrong key is not retried. Free AI services are sometimes overloaded ("This model is
   currently experiencing high demand"), which is why there is more than one model. Current ids are listed at
   https://ai.google.dev/gemini-api/docs/models; if *Test AI connection* reports 404, a model id does not exist any more.
   With another provider, set `Ai:FallbackModels` to that provider's models or to `[]`.
   **Time limits.** One try with one model: `Ai:TimeoutSeconds` (15). All tries together: `Ai:TotalTimeoutSeconds` (40).
   **Request.** The server first asks for JSON mode and low reasoning effort (`Ai:ReasoningEffort`); if the provider
   refuses those settings (400) it repeats the question once without them.
   **Language.** The server tells the AI which language to answer in, from the letters of the question:
   Hebrew, Arabic or Russian; everything else is answered in English.
   The notes the server itself adds to a reply exist in English and Hebrew, and Hebrew or Arabic messages are
   shown right-to-left in the chat.
4. Optional: connect the real PayPal Sandbox (see **Payments** below). Without it the PayPal button opens a built-in demo wallet.
5. Run (F5 in VS, or `dotnet run --launch-profile https`) **from this folder** and open https://localhost:7243

The shop itself needs no internet: Bootstrap, the icons, jQuery validation and the fonts (Bricolage Grotesque, Hanken Grotesk) are served from
`wwwroot/lib` (versions and licences in `wwwroot/lib/README.md`, font licences in `wwwroot/lib/fonts/`). Only the AI assistant, and PayPal when its keys are
set, call the internet.

On first start the database `FreeMarketDb` is created automatically (`EnsureCreated`) and seeded with
7 categories, 46 products (28 visible, 18 hidden), 5 users, 8 past orders, 7 demo reviews and 3 discounts.
28 products in 7 categories are on show: 12 new ones with the maker's own picture and 16 older ones with an illustration. The other 18 are complete but hidden, because past orders
point to some of them. To put one back in the shop: Admin → Products → Hidden → *Manage* → *Show in catalog*. A database made with the older catalog is
brought up to date once, at the next start (`DbSeeder.UpdateCatalogAsync`): new products added, 18 old ones hidden, orders and admin-made products untouched.
A database that already has the new products is not changed again: if the home page shows 12 products, show more in Admin → Products → Hidden, or recreate the database.
A database made before the reviews were added gets the `Reviews` table and the demo reviews at the next start; its orders, users and stock stay as they are.
All prices are in Israeli shekels (₪). The seeded discounts end at 23:59 on the 5th day after the first run or the catalog update (the limit is one week);
when they expire, set new ones in Admin → Products → *Manage* → *Set discount*, or recreate the database.
**Pictures.** 12 products use the makers' product pictures with the background cut away (`wwwroot/images/photos/cut/`). They belong to those
companies and are used only in this student project; `photos.json` in `wwwroot/images/photos/` and the page `/Home/PhotoCredits` name them.
The 34 older products (16 on show, 18 hidden) have illustrations: 3D models rendered for this project with one light and one camera style, without brand logos.
They are not photos, so small details of the real products may differ. `wwwroot/images/products/CREDITS.md` says how they were made.
Each of these has two files: `wwwroot/images/products/NAME.jpg` (800x600, white background, the address saved in the database) and
`wwwroot/images/products/cut/NAME.webp` (transparent background, what the pages show). `Services/ProductImages.cs` finds the right picture
by file name; a product that the admin adds with a picture of its own simply shows that picture.
**Look.** The site is light. The sun / moon button at the top switches to the dark look and the browser remembers it.
**Logo.** A shopping bag with the ribbon of light running through it: `Views/Shared/_Logo.cshtml`, and `wwwroot/favicon.svg` for the browser tab.
**Ribbon.** The ribbon of light (`wwwroot/js/ribbon.js`) draws itself while you scroll. With "show fewer animations" it is complete at once.
**iPhone card.** The home page has a card with one still picture of the two iPhones (`Views/Home/_PhoneScene.cshtml`, `wwwroot/images/iphones.webp`)
and the price of each colour from the database. It is left out when one of the two iPhones is not in the shop.
**3D view.** Products with an illustration have it, for example Dell XPS 14. Drag its picture to turn it; laptops also have *Close the lid*. There are no model files and no
3D library: each product is a function in `wwwroot/3d/models.js`, and the visitor's graphics card draws it (ray marching in `wwwroot/3d/shader.js`).
Without WebGL or a graphics card, or on a slow computer, the normal picture simply stays.
"Show fewer animations" in the system settings switches the automatic movement off.
To start over, delete the database in SSMS (or `DROP DATABASE FreeMarketDb`) and run again.
If you use LocalDB instead of SQL Express, change the connection string to
`Server=(localdb)\\MSSQLLocalDB;Database=FreeMarketDb;Trusted_Connection=True;TrustServerCertificate=True`.

### Demo accounts
| Role | Email | Password |
|---|---|---|
| Admin | admin@freemarket.com | Admin@123 |
| Customer | noa.levi@example.com | Customer@123 |
| Customer | daniel.cohen@example.com | Customer@123 |
| Customer | maya.friedman@example.com | Customer@123 |
| Customer | omer.shapiro@example.com | Customer@123 |

### Payments (sandbox only: no real money, nothing about a card is stored)

The checkout page offers **Card** and **PayPal**.

**Card.** A card sandbox built into the server (`Services/PaymentSimulator.cs`). It accepts only the test numbers below;
every other number, also a real one, is refused before anything happens. Any future expiry works (e.g. 12/29).
The code is any 3 digits, or 4 digits for American Express. The checkout page has a button for each card that fills the form.

| Card | Brand | Result |
|---|---|---|
| 4242 4242 4242 4242 | Visa | Approved |
| 5555 5555 5555 4444 | Mastercard | Approved |
| 3782 822463 10005 | American Express | Approved |
| 4000 0000 0000 0002 | Visa | Declined by the card issuer |
| 4000 0000 0000 9995 | Visa | Insufficient funds |
| 4000 0000 0000 0127 | Visa | Wrong security code |
| 4000 0000 0000 0119 | Visa | Processing error |

**PayPal, without keys (default).** The button opens a demo wallet inside this site. It says clearly that it is not
PayPal, asks for no login, and lets you approve or decline. The rest of the flow is the same as with the real sandbox.

**PayPal, with keys.** The server uses PayPal's REST API (Orders v2) on `https://api-m.sandbox.paypal.com/`:
create order → the customer approves on PayPal's sandbox site → capture → refund if the order is cancelled.
1. Log in at https://developer.paypal.com/dashboard/ → *Apps & Credentials* → **Sandbox** → *Default Application* (or *Create App*).
2. In this folder, with your own values between the quotes:
   ```
   dotnet user-secrets set "PayPal:ClientId" "<client id>"
   dotnet user-secrets set "PayPal:ClientSecret" "<secret>"
   ```
3. Restart the shop. Check it: log in as admin → Dashboard → **Test PayPal connection**.
4. Pay with the sandbox *personal* (buyer) account that PayPal created for you: *Testing Tools → Sandbox Accounts*.

The shop does not start with a live PayPal address, so it can never move real money.
The assignment counts an *approved* external payment sandbox as a bonus: ask the lecturer to approve it before the defense.

### Email (SMTP)

The shop writes an email when a customer signs up, pays (card or PayPal) or cancels an order, and when the admin changes
an order's status. The server sends it in the background over SMTP with TLS, so a mail server that is down never stops a purchase.

**Without an account (default).** Every email is saved as an `.eml` file in `App_Data/outbox` (not reachable from the site).
Admin → **Email** lists the last ones and shows each as the customer sees it.

**With Gmail.**
1. Turn on 2-Step Verification in your Google account, then create an app password at https://myaccount.google.com/apppasswords.
   It has 16 letters. Your normal Gmail password does not work here.
2. In this folder, with your own values between the quotes:
   ```
   dotnet user-secrets set "Smtp:User" "<your address>@gmail.com"
   dotnet user-secrets set "Smtp:Password" "<the app password>"
   ```
3. Restart the shop. Check it: log in as admin → **Email** → *Send a test email* to your own address.

For another provider change `Smtp:Host` and `Smtp:Port` (587, STARTTLS) in `appsettings.json`.
The demo customers have `example.com` addresses, where no mailbox exists. Their emails are always saved, never sent:
to receive one, register a customer with your own address.
Delete `App_Data` before you hand the project in, because the saved emails contain customer details.

## 2. Project structure (MVC)

```
Models/        Role, User, Category, Product, Cart/CartItem, Order/OrderItem, Review (EF Core entities, 9 tables)
Data/          ShopDbContext (constraints, indexes), DbSeeder, seed-products.json
ViewModels/    Form/list models with Data Annotations validation
Services/      Pricing, CartService, CheckoutService, CatalogService, ProductImages,
               PaymentSimulator (card sandbox), IPayPalGateway (PayPalSandboxGateway / PayPalDemoGateway, + PayPalOptions),
               EmailSender (SMTP, background queue), ShopEmails (the texts), SmtpOptions,
               ReviewService (reviews by purchasers), RecommendationService ("Picked for you"),
               AiAssistantService (+ AiOptions)
Controllers/   Home, Products, Reviews, Account, Cart, Checkout, Orders, Chat,
               Admin, AdminProducts, AdminCategories, AdminOrders, AdminCustomers
Views/         Razor views + shared partials (_Layout, _Logo, _CategoryStrip, _ProductList, _ProductCard, _Price, _ChatWidget...)
wwwroot/       css/site.css, js/site.js, js/cart.js, js/chat.js, js/checkout.js, js/account.js (login, register), images/, lib/
               js/ribbon.js (the ribbon of light), js/motion.js (3D view, flying picture, live card),
               js/pages.js (saved look, picture grows into its page)
               3d/ (the 3D view of the products with an illustration: viewer, shader, shapes, models, screens)
docs/          Feature document and defense guides (PDF + Markdown)
```

## 3. Where each requirement is implemented

| Requirement | Where |
|---|---|
| Roles Admin / Customer, guests browse + use AI | `[Authorize(Roles=...)]` on controllers, cookie auth in `Program.cs` |
| Register / login / logout, hashed passwords | `AccountController` (PasswordHasher, claims, cookie) |
| ≥25 products, ≥4 categories, no hardcoding | `Data/seed-products.json` → DB: 28 products in 7 categories on show, 46 stored, the others hidden and one click away in Admin → Products; views read DB only |
| DB-driven product count on home page | `HomeController.Index` (`CountAsync`) |
| Search name/category/keyword, filters, sorting, popularity | `CatalogService.SearchAsync` (computed in SQL) |
| Hide / remove (soft delete keeps orders) | `AdminProductsController.ToggleHidden / Delete` (`IsHidden`, `IsDeleted`, FK `Restrict`) |
| Invalid price / negative stock rejected | ViewModel `[Range]` + DB `CHECK` constraints |
| Discounts ≤7 days, crossed-out price | `DiscountViewModel.Validate`, `Pricing`, `_Price.cshtml` |
| Stock replenishment | `AdminProductsController.Restock` (atomic increment) |
| Customers & order history, order status | `AdminCustomersController`, `AdminOrdersController` |
| Cart (session for guests, DB for customers), Buy Now | `CartService`, `CheckoutController.BuyNow` |
| Server recalculates prices & checks stock | `CheckoutService.PlaceOrderAsync` |
| Last unit race → only one succeeds | conditional `UPDATE ... WHERE StockQuantity >= qty` inside a transaction |
| No duplicate order on double click / refresh | unique `CheckoutId` index + PRG redirect + JS button lock |
| Failed payment does not reduce stock | payment runs inside the transaction → rollback |
| Success and failure on demand, input validation | `PaymentSimulator.TestCards`, `CheckoutController.CheckCard` + annotations in `CheckoutViewModel` |
| PayPal | `CheckoutController.StartPayPalAsync / PayPalReturn / PayPalCancel`, `PayPalSandboxGateway`, `PayPalDemoGateway` |
| Payment method and reference on the order | `Order.PaymentMethod`, `Order.PaymentReference` (a transaction id, never card data) |
| HTTPS | `UseHttpsRedirection`, `[RequireHttps]` on checkout, secure cookies; HSTS is configured but only active outside Development (never on localhost) |
| AI chat via server only, key server-side | `ChatController.Ask` → `AiAssistantService` (HttpClient) |
| AI ids verified, DB values displayed, max 3, in stock | `ChatController.Ask` (validation block) |
| AI failure shows error, shop keeps working | `AiUnavailableException` → 502/503/504 JSON; admin "Simulate AI failure" |
| Customers can't see others' orders | `OrdersController.Details` → 403 |
| Email notifications (bonus) | `EmailSender` (SMTP queue), `ShopEmails`, called from `AccountController.Register`, `CheckoutController`, `OrdersController.Cancel`, `AdminOrdersController.UpdateStatus`; admin page `Admin/Email` |
| Reviews by purchasers (bonus) | `ReviewService`, `ReviewsController`, `_Reviews.cshtml`; only after a paid order, one per customer and product (unique index), 1 to 5 stars (validation + `CHECK`) |
| Personal recommendations (bonus) | `RecommendationService`, "Picked for you" on the home page; the assistant gets the names of the products the customer bought (`ChatController.Ask`) and nothing else the shop knows about the customer |
| Other bonuses | AI history (session), AI add-to-cart with confirm, multilingual replies, order cancellation with stock restore, external payment sandbox (PayPal) |

**The 8 optional features are all built.** Seven work: the AI ones need the AI key, and email to real mailboxes needs a Gmail app password (without it the emails are saved, not sent).
A test email sent through Gmail on 31 December 2026 arrived. Only the external payment sandbox still needs PayPal keys
and the lecturer's approval (without keys the built-in demo wallet runs).

**Write a review.** Log in as a customer who bought the product, open the product and press *Reviews*, or use *Write a review* in the order details.
The 7 reviews in a new database are demo data, written for the demo customers.

## 4. Defense demo script

1. **Home** – show the product count; log in as admin, add a product → count goes up; hide it → goes down.
2. **Catalog** – search "oled", filter Smartphones + max price 2000, sort by price (Galaxy A17, Galaxy A37), "On sale" (crossed-out prices).
   Scroll through the home page: the ribbon draws itself.
3. **Out of stock** – as admin set the stock of Galaxy A17 to 0: "Out of stock", no buy buttons. Set it back to 26.
4. **AI chat** – open DevTools → Network. Ask *"Phone under ₪2,000 with a good battery"*. Click the `Ask` request:
   method **POST**, request JSON `{"message":...}`, response JSON `{reply, products[...]}`, status **200**.
   Explain: browser → `ChatController` → DB products → `AiAssistantService` → AI API → ids validated → DB details back.
5. **Compare** – *"Compare Galaxy A37 and Galaxy A17"*; ask for a spec that is missing (e.g. weight of the iPhone 18 Pro Max) → "unavailable".
6. **AI failure** – Admin dashboard → *Simulate AI failure* → ask again → red error in chat, status **503**; catalog/cart still work.
   (Alternative: set `Ai:BaseUrl` to `http://localhost:9/` → status 503 "unreachable".)
7. **Cart & checkout** – as a guest add items (session cookie), log in (cart merged), change quantities (JSON POST `/Cart/UpdateJson`, 400 if above stock).
8. **Payment** – test card `...0002` → declined, stock unchanged; `4242...` → order created; press F5 / Back+submit → same order, stock reduced once.
   Then choose **PayPal** → decline → back at checkout with a message; again → approve → order "PayPal · Paid". Cancel it → "Refunded", stock restored.
9. **Security** – as a customer open `/Admin` → 403; open another customer's order → 403; wrong URL → 404.
10. **Status codes / cookies** – show `FreeMarket.Auth` and `FreeMarket.Session` cookies in DevTools → Application.
11. **Reviews** – log in as the demo customer Noa, open Apple AirPods Pro 2 → *Reviews*: change the stars and save. Open a product Noa did not buy: no form.
12. **Personal recommendations** – on the home page show *Picked for you*; ask Nova *"What goes well with my past orders?"*.
