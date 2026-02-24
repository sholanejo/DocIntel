namespace DocIntel.Domain.Enums;

public enum DocumentType
{
    Invoice = 0,
    Receipt = 1,
    KycDocument = 2
}

public enum ProcessingStatus
{
    Pending = 0,
    Extracting = 1,
    Validating = 2,
    Completed = 3,
    Failed = 4
}
