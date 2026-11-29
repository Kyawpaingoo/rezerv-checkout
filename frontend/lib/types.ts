export type PaymentType = "OneTime" | "Recurring";

export type TransactionStatus = "Pending" | "Succeeded" | "Failed";

export type Customer = {
  id: number;
  firstName: string;
  lastName: string;
  email: string;
  fullName: string;
};

export type Product = {
  id: number;
  name: string;
  description: string;
  price: number;
  currency: string;
  paymentType: PaymentType;
};

export type CustomerCard = {
  id: number;
  maskedCardNo: string;
  createdAt: string;
};

export type CheckoutRequest = {
  customerId: number;
  productId: number;
  customerCardId: number | null;
};

export type CheckoutResponse = {
  invoiceNo: string;
  status: TransactionStatus;
  redirectUrl: string | null;
};

export type Transaction = {
  invoiceNo: string;
  status: TransactionStatus;
  customerId: number;
  productId: number;
  productName: string;
  amount: number;
  currency: string;
  paymentChannel: string | null;
  // Readable name of paymentChannel (e.g. "Mastercard"), computed by the API.
  paymentMethod: string | null;
  maskedCardNo: string | null;
  failureReason: string | null;
  createdAt: string;
  paidAt: string | null;
};

export type ProblemDetails = {
  status?: number;
  title?: string;
  detail?: string;
};
