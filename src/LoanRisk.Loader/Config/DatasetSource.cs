namespace LoanRisk.Loader.Config;

/// <summary>
/// Where the Lending Club data comes from. The file is Lending Club's public "accepted loans
/// 2007 to 2018Q4" export, as published on Kaggle (wordsforthewise/lending-club) and mirrored
/// without a login on Hugging Face. The checksum pins the exact file the README numbers came from.
/// </summary>
internal static class DatasetSource
{
    public const string FileName = "accepted_2007_to_2018Q4.csv";

    public const string Url =
        "https://huggingface.co/datasets/codesignal/lending-club-loan-accepted/resolve/main/" + FileName;

    public const long SizeBytes = 1_675_133_810;

    public const string Sha256 = "3eae03c28fd9d2e8a076ebeb73507e8d4d0f44d90500decdb0936e0933d1f36a";
}
