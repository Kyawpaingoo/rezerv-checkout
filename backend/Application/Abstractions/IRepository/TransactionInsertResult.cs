namespace Application.Abstractions.IRepository;

// What ITransactionRepository.InsertAsync did. The two duplicates need opposite handling, so they are
// kept apart: a repeated Idempotency-Key is a replay, while a repeated invoiceNo is an unlucky draw.
public enum TransactionInsertResult
{
    Inserted,

    // Another request with the same Idempotency-Key got there first: answer with its transaction.
    DuplicateIdempotencyKey,

    // Another checkout already uses this invoiceNo: generate a new one and insert again.
    DuplicateInvoiceNo
}
