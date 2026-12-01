using System;
using System.Collections.Generic;
using System.Text;

namespace Domain.Enums;

// Lifecycle status of a transaction.
public enum TransactionStatus
{
    Pending,
    Succeeded,
    Failed
}
