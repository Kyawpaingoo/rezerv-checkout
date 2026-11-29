"use client";

import { useEffect, useState } from "react";
import { ApiError, getTransaction, inquireTransaction } from "@/lib/api";
import type { Transaction } from "@/lib/types";

const pollIntervalMs = 3000;
const maxPolls = 40;

export type TransactionStatusState =
  | { kind: "loading" }
  | { kind: "loaded"; transaction: Transaction; stillPendingAfterMaxPolls: boolean }
  | { kind: "not-found" }
  | { kind: "error" };

// Polls while the payment is Pending: the notification can arrive before or after the browser does.
// Stops after maxPolls (about two minutes); checkAgain starts a new round.
// The first poll of each round asks the API to run Payment Inquiry: that confirms a saved-card payment
// when the browser comes back from 3-D Secure. Later polls only read, so 2C2P isn't asked every 3 s.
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
        const fetchStatus = polls === 1 ? inquireTransaction : getTransaction;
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
