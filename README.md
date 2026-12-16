# Black Lace Resin

A .NET 10 Razor Pages catalog using SQLite. The owner confirmed the initial listing prices and one of each piece. On first run the application imports the 27 listings and available photos; it upgrades the earlier preview database without replacing existing products. Photos are converted to JPEG with thumbnails and stored in the database. Some supplied listing photos are missing, including all photos for the blue two-headed bat. Add missing photos through the owner interface; copying files into the portfolio folder does not import them later. The included SixLabors license is discovered by the ImageSharp build; keep it private and do not commit it.

## Running and administration

Run `dotnet run`, open the site, and choose **Register**. Use an email address or username to register and sign in; email addresses are not verified. The first successfully registered account is immediately signed in and becomes the administrator. **Before making the site publicly accessible, register that first account yourself**: anyone who reaches an uninitialized site can claim administrator access. Use a unique password of at least 12 characters. The previous `Admin__Password` shared login is no longer used and old sessions must sign in again.

Other people can register their own accounts. An administrator can use **Owner → Manage users** to grant administrator access to a registered user. Admins can manage the whole site and read customer requests; grant access only to trusted people. Promotion takes effect on the user's next request, even if they are already signed in. There is currently no password reset, account deletion, administrator demotion, or email verification; plan account recovery before launch.

Protect and persist the `App_Data/keys` directory and the `App_Data/catalog.db` database, and restrict filesystem access to the application account. Back up the database before upgrades and regularly thereafter, including account password hashes, images and requests. Do not expose `App_Data`, the license file, or configuration through the web server.

The owner can create, edit, archive and restore products; upload, remove and select a featured image; edit home, about and privacy text and the home image; and read or delete requests. Quantity zero moves a product from the shop to the portfolio; increasing quantity moves it back. Archiving hides it from both without deleting its history. Visitors can request a similar piece from the portfolio. Uploaded images are limited to 15 MB, decoded, re-encoded as JPEG and resized for thumbnails.

## Before publishing

Checkout, PayPal and order history are not implemented. Inventory changes are manual; do not use this as a live payment or order system. Accounts store usernames and password hashes. Requests store the visitor's name, email, message, piece and timestamp until the owner deletes them; they are not anonymous. Review and update the editable privacy notice with a business contact, retention policy, hosting practices and any other legally required disclosures. Arrange an appropriate process for reviewing and deleting requests. Customers are not emailed automatically.

Production requests must reach the application over HTTPS; the app rejects HTTP outside Development. Forwarded proxy headers are not enabled, so a TLS-terminating reverse proxy requires explicit trusted-proxy configuration before use. IP-based throttling sees the connecting proxy address unless trusted forwarding is configured; the in-memory limits are per application instance. Secure the hosting environment before public deployment. A production commerce launch additionally needs payment verification, stock concurrency, shipping/tax policies and a corresponding privacy review.

The listing document, original portfolio files and banner are included in publish output. Product and welcome images are served from the database. The layout banner is served directly from the root `banner.png` without conversion to preserve transparency. The original portfolio files and listing document are not served.
