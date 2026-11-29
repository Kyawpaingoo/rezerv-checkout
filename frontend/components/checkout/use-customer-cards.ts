"use client";

import { useEffect, useState } from "react";
import { getCustomerCards } from "@/lib/api";
import type { CustomerCard } from "@/lib/types";

type CardsResult = {
  customerId: number;
  cards: CustomerCard[];
  failed: boolean;
};

export function useCustomerCards(customerId: number | null) {
  const [result, setResult] = useState<CardsResult | null>(null);

  useEffect(() => {
    if (customerId === null) {
      return;
    }

    const controller = new AbortController();
    getCustomerCards(customerId, controller.signal)
      .then((cards) => setResult({ customerId, cards, failed: false }))
      .catch(() => {
        if (!controller.signal.aborted) {
          setResult({ customerId, cards: [], failed: true });
        }
      });

    return () => controller.abort();
  }, [customerId]);

  // A result for a previously selected customer counts as still loading.
  const current = result?.customerId === customerId ? result : null;

  return {
    cards: current?.cards ?? [],
    isLoading: customerId !== null && current === null,
    loadFailed: current?.failed ?? false,
  };
}
