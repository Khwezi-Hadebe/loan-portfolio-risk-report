# Test fixture: `loans_sample.csv`

The real 151-column Lending Club header with seven hand-written loans and the two
"Total amount funded..." footer lines the real file ends with. Each row covers a case
the loader or the risk model has to get right. The data's as-of month is March 2019
(the latest `last_pymnt_d`, from loan 1005).

| id   | Grade | Term | State (region) | Issued   | Status                          | Why it is here                                    | Expected in `dw.loan`                                   |
|------|-------|------|----------------|----------|---------------------------------|---------------------------------------------------|---------------------------------------------------------|
| 1001 | A3    | 36   | NY (Northeast) | Jan 2014 | Fully Paid                      | plain good loan, `10+ years` employment           | resolved, matured, no loss                              |
| 1002 | A4    | 36   | CA (West)      | Feb 2014 | Charged Off                     | default with a recovery                           | default; loss 12,000 - 4,000 - 500 = 7,500; 13 months on book |
| 1003 | C2    | 36   | TX (South)     | Mar 2014 | Fully Paid                      | quoted `desc` with a comma, `< 1 year` employment | resolved, no loss                                       |
| 1004 | D1    | 60   | IL (Midwest)   | Jun 2015 | Default                         | old `18.25%` rate format, blank optional fields, never paid | default; loss 17,500; 0 months on book; not matured (term ends 2020) |
| 1005 | B4    | 36   | WA (West)      | Dec 2017 | Current                         | still running, `n/a` employment                   | not resolved, not matured                               |
| 1006 | B1    | 36   | FL (South)     | Jan 2016 | Fully Paid                      | bad interest rate `not-a-rate`                    | rejected by the loader, never staged                    |
| 1007 | B5    | 36   | MA (Northeast) | Jan 2010 | Does not meet the credit policy. Status:Charged Off | policy-exception status | default; loss 15,000 - 6,000 - 200 = 8,800            |

Totals the integration tests check: 6 loans, 5 resolved, 3 defaults (rate 0.6),
principal loss 33,800 over 65,000 resolved funded principal (loss rate 0.52).
