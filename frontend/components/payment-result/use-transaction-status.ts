"use client";

import { useEffect, useState } from "react";
import { ApiError, getTransaction, inquireTransaction } from "@/lib/api";
import type { Transaction } from "@/lib/types";

const pollIntervalMs = 3000;
const maxPolls = 40;
// Every 5th poll (about every 15 s) asks 2C2P instead of only reading our database.
const inquiryEveryPolls = 5;

export type TransactionStatusState =
  | { kind: "loading" }
  | { kind: "loaded"; transaction: Transaction; stillPendingAfterMaxPolls: boolean }
  | { kind: "not-found" }
  | { kind: "error" };

// Polls while the payment is Pending: the notification can arrive before or after the browser does.
// Stops after maxPolls (about two minutes); checkAgain starts a new round.
// Poll 1, 6, 11, ... of each round asks the API to run Payment Inquiry: that confirms a saved-card payment
// when the browser comes back from 3-D Secure, and settles a hosted-page payment whose notification never
// comes (2C2P sends none when the customer cancels). The other polls only read, so 2C2P isn't asked every 3 s.
export function useTransactionStatus(invoiceNo: string) {
  const [state, setState] = useState<TransactionStatusState>({ kind: "loading" });
  const [round, setRound] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    let timer: ReturnType<typeof setTimeout> | undefined;
    let polls = 0;

    function scheduleNextPoll() {
      timer = setTimeout(poll, pollIntervalMs);
    }

    async function poll() {
      polls += 1;
      const isLastPoll = polls >= maxPolls;

      try {
        const shouldInquire = (polls - 1) % inquiryEveryPolls === 0;
        const fetchStatus = shouldInquire ? inquireTransaction : getTransaction;
        const transaction = await fetchStatus(invoiceNo, controller.signal);
        const isPending = transaction.status === "Pending";
        setState({ kind: "loaded", transaction, stillPendingAfterMaxPolls: isPending && isLastPoll });
        if (isPending && !isLastPoll) {
          scheduleNextPoll();
        }
      } catch (error) {
        if (controller.signal.aborted) {
          return;
        }
        if (error instanceof ApiError && error.status === 404) {
          setState({ kind: "not-found" });
          return;
        }
        if (isLastPoll) {
          setState({ kind: "error" });
          return;
        }
        scheduleNextPoll();
      }
    }

    poll();

    return () => {
      controller.abort();
      clearTimeout(timer);
    };
  }, [invoiceNo, round]);

  return { state, checkAgain: () => setRound((current) => current + 1) };
}
