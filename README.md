# Umbraco Commerce Demo Store

Welcome to the Umbraco Commerce Demo Store, an example webstore setup using Umbraco Commerce in [Umbraco](https://umbraco.com).

![Screenshot](assets/screenshot.png)

> This is the demo for the latest version of Umbraco Commerce. Demos for older versions live on the `support/{major}.x` branches, for example [`support/17.x`](https://github.com/umbraco/Umbraco.Commerce.DemoStore/tree/support/17.x).
 
## About this Demo

In this demo you will find a fully configured basic webstore using Umbraco Commerce on Umbraco. The store is based around a fictitious tea retailer called Blendid which lists a variety of teas from multiple companies and also displays them in categories. Where products have multiple pricing options, variant nodes are used to provide buying options for those particular product choices.

The site also showcases a basic shopping cart setup with cart management features via the Umbraco Commerce API as well as a checkout flow following all the main steps required for a Umbraco Commerce order entity. On checkout, there will also be examples of order confirmation emails that will be sent (**TIP** Use something like [Papercut](https://github.com/ChangemakerStudios/Papercut) to capture these without them needing to be actually sent).

In the back office you'll find a suggested content structure for a working Umbraco Commerce webstore and you'll also be able to browse the store setup and example orders in the settings and commerce sections respectively.

## System Requirements

To get started with the Umbraco Commerce demo store you will need:

* .NET SDK 10.0.100 or newer.
* Optionally, an IDE such as Visual Studio, Visual Studio Code or JetBrains Rider. You can also run the site from the command line.

Umbraco Engage 19 requires SQL Server for both Engage and the CMS. The bundled SQLite database cannot run the Engage migrations.

## Getting Started

Clone or download this repository locally.

````
git clone https://github.com/umbraco/Umbraco.Commerce.DemoStore.git
````

Before starting the site, import `.\db\UmbracoCommerceDemoStore_v19.0.0-beta.1.bacpac` using Data-tier application (or `sqlpackage /a:Import`) and update `ConnectionStrings` in the web project’s ignored `appsettings.Development.json` with your local credentials.
```json
{
  "ConnectionStrings": {
    "umbracoDbDSN": "Server=.;Database=UmbracoCommerceDemoStore_v19.0.0-beta.1;User Id={your_db_username};Password={your_db_password};TrustServerCertificate=true;",
    "umbracoDbDSN_ProviderName": "Microsoft.Data.SqlClient"
  }
}
```

Once you have all the files downloaded you can open the `Umbraco.Commerce.DemoStore.sln` solution file in the root of the repository in Visual Studio. Make sure the `Umbraco.Commerce.DemoStore.Web` project is the startup project by right clicking the project in the Solution Explorer and choosing `Set as StartUp Project`, and then press `Ctrl + F5` to launch the site.

To run it from the command line instead:

````
dotnet run --project src/Umbraco.Commerce.DemoStore.Web
````

The site then runs at `https://localhost:44322`.

If the database is older than the packages the site uses, it upgrades the database automatically the first time it runs.

To log in to the back office, use these credentials:

* **Email** `admin@example.com`
* **Password** `password1234`


## License

Copyright © 2023 Umbraco

This demo store is [licensed under MIT](LICENSE.md). The core Umbraco Commerce product is licensed under Umbracos commercial license.

