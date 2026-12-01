namespace Application.Abstractions.IRepository;

// Outcome of inserting a transaction.
public enum TransactionInsertResult
{
    Inserted,

    // Same Idempotency-Key already exists: replay it.
    DuplicateIdempotencyKey,

    // Invoice number taken: generate a new one and retry.
    DuplicateInvoiceNo
}
