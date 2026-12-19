import { useQuery } from "@tanstack/react-query";
import { api } from "../lib/apiClient";
import type { Me } from "./types";

export const meKeys = {
  all: ["me"] as const,
};

/** The signed-in user and their company's settings. Rarely changes in a session. */
export function useMe() {
  return useQuery({
    queryKey: meKeys.all,
    queryFn: () => api<Me>("/api/v1/me"),
    staleTime: 5 * 60_000,
  });
}
