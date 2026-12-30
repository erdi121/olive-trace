# Olive trace

[![tests](https://github.com/erdi121/olive-trace/actions/workflows/tests.yml/badge.svg)](https://github.com/erdi121/olive-trace/actions/workflows/tests.yml)

Type the code on a bottle of olive oil and see which groves the oil grew in. When something is
wrong with the olives, find every bottle that holds them and every customer who bought one.

Built with C#, ASP.NET Core, Entity Framework Core and PostgreSQL.

![Home page: oil from 16 groves flows into one lot, and its bottles went to seven countries](docs/images/trace.png)

Kodra Estate is an invented company and all data is simulated.

## What it does

- **Trace a bottle.** Everyone can look up a code and see groves, harvest dates and lab values. Staff
  also see the customers.
- **Recall a delivery.** One delivery of olives can end up in many lots. The quality manager sees all
  of them, blocks what is still in stock with one button and gets the list of customers to call.
- **Record the day at the mill.** Deliveries, pressing, lab results, bottling and shipments. The app
  refuses what cannot be true, such as shipping more bottles than there are, and says why.
- **Prove what happened.** Entries are final. Each one carries a fingerprint of the one before it, and
  one button checks the whole history.

![Recall page: one delivery is in nine lots, 361 units went to 20 customers](docs/images/recall.png)

EU food law asks every food company for this: one step back to the supplier and one step forward to
the customer (Regulation 178/2002, Article 18).

## Run it

You need the .NET 10 SDK. The app starts with three harvests of sample data and keeps new entries in
memory, so no database is needed.

```
git clone https://github.com/erdi121/olive-trace.git
cd olive-trace
dotnet run --project src/OliveTrace.Web
```

Then open http://localhost:5080. To keep entries in PostgreSQL, use Docker instead:

```
docker compose up --build
```

### Five minutes with the app

1. Look up `L26-0094` on the home page.
2. Sign in as quality manager. Open Recall, enter `D26-0035`, write a reason and block the 9 lots.
3. Sign out, sign in as mill operator and open lot `L26-0116`. The form for shipments is gone.
4. Open Cellar and select tank T04. No bottles can be filled there, because the lab has not tested
   two of its batches. The quality manager can enter the results on the Lab page.
5. Open Activity and check all entries.

## How it works

```mermaid
flowchart TB
    B["Browser"] -->|"pages and forms"| L["Ledger<br>one change at a time"]
    P["Other programs"] -->|"JSON API"| L
    L -->|"applies events"| E["Estate<br>groves, tanks, lots"]
    L -->|"saves events"| S[("Event store<br>PostgreSQL<br>or memory")]
    L <-->|"allowed or not?"| O["Operations<br>the rules of the mill"]
    E --> T["Tracing<br>back to the groves,<br>on to the customers"]
```

Every rule is a plain function from the current state to a decision. It either returns what happened
or tells the user what to correct:

```csharp
public static Decision Move(this Estate estate, NewTransfer input)
{
    var from = estate.Tanks.GetValueOrDefault(input.FromTank);
    var to = estate.Tanks.GetValueOrDefault(input.ToTank);
    var kind = to?.Holds.Name().ToLowerInvariant();
    return new Checks()
        .CanGive(from, input.Litres, input.At, nameof(input.FromTank))
        .CanReceive(to, input.Litres, input.At, nameof(input.ToTank))
        .That(
            input.FromTank != input.ToTank,
            nameof(input.ToTank),
            "Choose two different tanks.")
        .That(
            from is null || to is null || from.Holds == to.Holds,
            nameof(input.ToTank),
            $"{input.ToTank} holds {kind} oil. Different kinds are never mixed.")
        .Then(() =>
        [
            new OilMoved(input.FromTank, input.ToTank, input.Litres, input.At),
        ]);
}
```

Functions like this need no database and no web server, so they are easy to test.

## Decisions worth explaining

**The history is the data.** What was in the tank when this bottle was filled? A table that is
overwritten cannot answer that. The app stores events, such as "moved 500 litres from T01 to T02",
and works out the current state from them.

**A tank is a blend.** Oil from many batches mixes in one tank. Whatever is taken out holds every
batch in the same share as the tank. Litres are counted to the millilitre, and the parts always add
up exactly: a thousand random movements never create or lose a drop.

**The current state is in memory and never changes.** All 22,922 events load at the start. A new event
gives a new state, so a page always reads one consistent picture without locks. With millions of
events, the app would need to save the state from time to time.

**Two copies of the app can share one database.** The number of an event is its primary key. When
another copy was faster, the database refuses the number, the app reads the new events and checks
the rule again.

**The database protects the history too.** Triggers refuse updates and deletes. If someone gets
around them, the chain of fingerprints breaks. Only a person who recalculates the whole chain could
hide a change. To catch that as well, the newest fingerprint would have to be stored somewhere else.

**No JavaScript.** The server renders the pages and draws the diagrams as SVG. The browser is told to
load nothing from other sites and to run no scripts at all.

**The answer key comes from another language.** The sample data is made by a simulation in Python. It
also writes down the blend of every lot. The C# code has to arrive at the same blends for all 376
lots, although the two share no code.

## The API

| Request | Who | What it does |
|---|---|---|
| `GET /api/lots/{code}` | everyone | Where a bottle comes from |
| `GET /api/recalls/{delivery}` | with a key | Affected lots and customers |
| `POST /api/deliveries` | with a key | Records olives, for example from the weighbridge |
| `POST /api/shipments` | with a key | Records a shipment |
| `GET /api/export/{table}.csv` | with a key | Tables for a data warehouse |

The key goes into the header `X-Api-Key`. [`docs/api.http`](docs/api.http) has an example of each.
[olive-oil-analytics](https://github.com/erdi121/olive-oil-analytics) is the data warehouse of the
same company.

## Tests

```
dotnet test
```

The 126 tests cover the rules of the mill, the arithmetic of the blends and the chain of events. They
also start the whole app and use it over HTTP: every link, every form, both roles and the API. One of
them plays a whole day, from the truck to the recall.

Five tests need a PostgreSQL server. They are skipped unless `OLIVETRACE_TEST_SERVER` holds a
connection string. On GitHub they always run.

## What a real mill would still need

- Real accounts. The demo lets you choose a role without a password.
- Pages to add groves, tanks, products and customers.
- A way to correct typing mistakes. Entries are final, so a correction has to be an entry of its own.

## Folders

| Folder | Content |
|---|---|
| `src/OliveTrace.Core` | The estate, its rules, tracing and the event chain. Depends on nothing else |
| `src/OliveTrace.Postgres` | Keeps events in PostgreSQL |
| `src/OliveTrace.Web` | Pages, API and sample data |
| `tests/OliveTrace.Tests` | All tests |
| `db/schema.sql` | The one table of the app |
