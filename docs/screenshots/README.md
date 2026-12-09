# Screenshots to capture

These can only be taken after building the report in Power BI Desktop (see `docs/powerbi/README.md`). Save them here as PNG at 1280 x 720 with the names below; the main README links to them.

| File                          | What to show                                                                 |
|-------------------------------|------------------------------------------------------------------------------|
| `01-portfolio-overview.png`   | Page 1 with no slicers applied (all regions, all terms)                      |
| `02-default-rate-by-grade.png`| Page 2, 36-month loans: the default rate and interest rate combo chart       |
| `03-vintage-matrix.png`       | Page 3: the grade by vintage-year matrix with its colour gradient             |
| `04-vintage-curves.png`       | Page 4: 36-month curves for the 2012 to 2017 vintages, 2016 in orange          |
| `05-rls-west-analyst.png`     | Page 5 using View as > `west.analyst@example.co.za` (Regional analyst): only West shows |
| `06-model-view.png`           | Model view showing the relationships                                         |
| `07-ssms-rls.png` (optional)  | SSMS or Azure Data Studio running `EXECUTE AS USER = 'analyst_west'; EXEC rpt.usp_region_summary;` |
