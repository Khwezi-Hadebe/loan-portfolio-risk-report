# Power BI build guide

A `.pbix` file is a binary I can't produce or review in git, so this folder has everything needed to build the report in Power BI Desktop in about an hour: the Power Query code, the DAX, the security roles, the theme and a page-by-page layout.

| File                         | What it is                                                  |
|------------------------------|-------------------------------------------------------------|
| `power-query/*.pq`           | One M query per table, plus the two parameters               |
| `model.dax`                  | Calculated tables (`Date`, `Grade`) and every measure        |
| `rls-roles.dax`              | The "Regional analyst" and "All regions" roles               |
| `theme/loan-risk-theme.json` | Colours, fonts and card styling. The palette hex codes live only here |

## 1. Before you start

1. SQL Server running and loaded: `make up deploy load` (see the main README).
2. A login for Power BI: set `POWERBI_READER_PASSWORD` in `.env`, then `make powerbi-login`. This creates `powerbi_reader`, which can only `EXECUTE` the `rpt` procedures and sees every region. Row-level security for viewers is applied in Power BI (step 5), from the same access table.
3. Power BI Desktop (Windows, free). If you're on a Mac, run it in a Windows VM and use your Mac's IP address instead of `localhost` in the `SqlServer` parameter.

## 2. Get the data

1. Home > Transform data > Manage Parameters > New: `SqlServer` = `localhost,1433` and `SqlDatabase` = `loan_portfolio_risk_report` (both Text).
2. For each file in `power-query/` (except `00_parameters.pq`): Home > New Source > Blank Query > Advanced Editor, paste the code, and name the query after the file (`LoanBook`, `Geography`, `Region`, `VintageCurve`, `UserRegion`, `Snapshot`).
3. When asked for credentials choose **Database**, user `powerbi_reader` and the password from `.env`. Accept the prompt to run native database queries (each query is one `EXEC rpt.usp_*` call).
4. Close & Apply. `LoanBook` should load about 353,000 rows; `VintageCurve` about 3,800.

Why stored procedures rather than tables: report users get `EXECUTE` on one schema and nothing else, and any change to the logic happens in SQL, where it is version-controlled and tested, not inside the `.pbix`.

## 3. Model

```mermaid
erDiagram
    Region ||--o{ Geography : "region_code"
    Region ||--o{ VintageCurve : "region_code"
    Geography ||--o{ LoanBook : "state_code"
    Date ||--o{ LoanBook : "Date = issue_month"
    Grade ||--o{ LoanBook : "grade"
    UserRegion }o..o{ Region : "no relationship; used by RLS"
```

1. Add the calculated tables `Date` and `Grade` from `model.dax`. Mark `Date` as a date table on `[Date]`.
2. Relationships (all single direction, one to many):
   - `Region[region_code]` to `Geography[region_code]`
   - `Region[region_code]` to `VintageCurve[region_code]`
   - `Geography[state_code]` to `LoanBook[state_code]`
   - `Date[Date]` to `LoanBook[issue_month]`
   - `Grade[grade]` to `LoanBook[grade]`
3. Leave `UserRegion` and `Snapshot` unrelated. Hide `UserRegion`.
4. Sort `Grade[grade]` by `Grade[Grade Order]`. Hide the raw key columns on `LoanBook` (`state_code`, `grade`, `issue_month`) so people use the dimension columns.
5. Create a `Measures` table (Enter data, one column, then hide the column) and add every measure from `model.dax`. Formats: rates as percentage with 1 decimal place, amounts as currency with no decimals, counts as whole numbers with thousands separators.

## 4. Theme

View > Themes > Browse for themes > `theme/loan-risk-theme.json`.

The palette is cream (60%: page and cards), navy (30%: text, axes, the main series) and orange (10%: defaults, losses and the one number on each page that needs attention). Every text colour in the theme passes WCAG AA on its background (navy on cream is 12.9:1). Orange on cream is only 2.95:1, so use it for bars, lines and large KPI numbers, never for small text. For orange text, use the darker `#B8470B` (5.2:1).

Cards get a 14 px corner radius, a thin sand border and a soft navy shadow at 90% transparency. On a cream page that reads as lightly raised glass without hurting legibility. Canvas size: 16:9, 1280 x 720.

## 5. Row-level security

1. Modeling > Manage roles > New role **Regional analyst**. Add the two table filters from `rls-roles.dax` (on `Region` and on `UserRegion`).
2. New role **All regions** with no filters.
3. Test with Modeling > View as > Other user: `west.analyst@example.co.za` with "Regional analyst" should show only West; `central.manager@example.co.za` shows Midwest and South; an unknown address shows nothing.
4. After publishing, assign people to the roles in the Power BI service (semantic model > Security). Viewers must have **Viewer** permission on the workspace, not Contributor, or RLS does not apply to them.

How the two layers fit together:

| Who                           | Where they query     | What enforces the region filter                  |
|-------------------------------|----------------------|--------------------------------------------------|
| Analyst in SSMS / Excel / an app | SQL Server directly | The SQL Server security policy on `dw.loan` (`USER_NAME()`) |
| Viewer of the Power BI report | The Power BI model   | The "Regional analyst" role (`USERPRINCIPALNAME()`) |
| Power BI refresh              | SQL Server as `powerbi_reader` | Nothing: it is in `risk_all_regions` so the model gets every region |

Both read `sec.region_access`, so an admin grants access in one place: `EXEC sec.usp_grant_region @principal_name = N'name@company.co.za', @region_code = 'W';`.

## 6. Pages

Every page has the same frame: a navy title bar across the top (title on the left, `[As Of Label]` and `[Regions In View]` on the right in small cream text), slicers down a 200 px left rail (Term, Region, Vintage Year), and the content on cream cards with 16 px gaps.

### Page 1: Portfolio overview

The question: how big is the book and how is it performing?

- **KPI row** (six cards): `Loans`, `Funded Amount`, `Default Rate` (orange number, subtitle `[KPI Default Rate Subtitle]`), `Loss Rate`, `Share Resolved`, `Late 31-120 Loans`.
- **Line chart**, 2/3 width: `Funded Amount` by `Date[Month]`. One navy line. Shows Lending Club's growth from 2012.
- **Bar chart**, 1/3 width: `Default Rate (Matured)` by `Grade[grade]`. Navy bars, with the highest bar in orange via conditional formatting (rule: value is max).
- **Small table** at the bottom: `Region[region_name]`, `Loans`, `Default Rate`, `Loss Rate`.

### Page 2: Default rate by grade

The question: does the grade predict default, and is the price right?

- **Combo chart** (columns and line): columns `Default Rate (Matured)` by `Grade[grade]` (navy), line `Avg Interest Rate` (orange). The two climb together from A to G: that is risk-based pricing working as intended.
- **Line chart**: `Default Rate (Matured)` by `LoanBook[sub_grade]` (A1 to G5), with a constant line at the book's default rate. Default risk rises almost every step.
- **Table**: grade, `Loans`, `Default Rate (Matured)`, `Loss Rate`, `Avg Interest Rate`, `Default Rate vs Book`. Conditional formatting on `Default Rate vs Book`: diverging colours from the theme (good, neutral, bad).
- **Term** slicer kept on this page, defaulted to 36 months, with a text box: "Matured loans only: every loan has reached the end of its term."

### Page 3: Vintage analysis

The question: are newer loans better or worse than older ones?

- **Matrix**: rows `Grade[grade]`, columns `Date[Vintage Year]`, values `Default Rate`. Background colour: gradient from cream (`minimum`) through sand to deep orange (`maximum`) from the theme. Turn off subtotals.
- **Line chart**: `Default Rate` and `Defaults To Date Rate` by `Date[Vintage Quarter]`, 36-month loans. Tooltip: `Share Resolved`, `Maturity Note`.
- **Card** under the chart: "Vintages after 2015 are still maturing: their default rate counts only loans that have already finished."
- Filter the page to 36-month loans; 60-month vintages have their own bookmark (button: "Show 60-month loans").

### Page 4: Vintage curves

The question: at the same age, are vintages defaulting faster?

- **Line chart**: x-axis `VintageCurve[months_on_book]` (continuous, 0 to 60), y-axis `Cumulative Default Rate`, legend `VintageCurve[vintage]`. Filter `VintageCurve[term_months]` = 36 and vintages 2012 to 2017. Use the palette's data colours in order; highlight 2016 in orange by setting that series colour.
- **Reference lines** at 12, 24 and 36 months (dashed, sand).
- **Table** to the right: vintage, cumulative default rate at 12 and 24 months (two measures filtered with `VintageCurve[months_on_book] = 12` and `= 24`, or a matrix with `months_on_book` filtered to 12, 24, 36).
- Text box: "Timing is months from issue to the last payment, because Lending Club data has no charge-off date."

### Page 5: Regions and access

The question: how do regions compare, and what can I see?

- **Bar chart**: `Default Rate` by `Geography[state_name]`, sorted descending, top 15. Tooltip: `Loans`, `Loss Rate`.
- **Clustered bar**: `Default Rate` by `Region[region_name]`, with `Default Rate vs Book` as data labels.
- **Card**: `[Viewing As]` and `[Regions In View]`. Under RLS, a West analyst sees "West" here and on every other page.
- Don't use a map visual: it needs Bing and sends location data outside the tenant.

## 7. Empty and error states

- Every card and chart has "No data" text set (Format > Visual > General > Title shows the visual name; set the "no data" message where the visual supports it, otherwise add a text box behind the visual that says "No loans in your selection"). A viewer with no region rows sees this rather than a broken page.
- If a refresh fails because SQL Server is down, Power BI keeps the last good data and shows the refresh error in the service; the `As Of Label` shows which data is on screen.

## 8. Publish (optional)

Publishing needs a Power BI Pro or Premium Per User licence and, for scheduled refresh from a local SQL Server, an on-premises data gateway. Neither is needed to build and test the report in Desktop. See `NEXT_STEPS.md`.
