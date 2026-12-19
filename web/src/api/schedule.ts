import { useQuery, keepPreviousData } from "@tanstack/react-query";
import { api } from "../lib/apiClient";
import type { ScheduleResponse } from "./types";

export const scheduleKeys = {
  all: ["schedule"] as const,
  range: (from: string, to: string) => [...scheduleKeys.all, { from, to }] as const,
};

/** Jobs scheduled between two company-local dates (YYYY-MM-DD), inclusive. */
export function useSchedule(from: string, to: string, enabled = true) {
  return useQuery({
    queryKey: scheduleKeys.range(from, to),
    queryFn: () =>
      api<ScheduleResponse>(`/api/v1/schedule?${new URLSearchParams({ from, to })}`),
    placeholderData: keepPreviousData,
    enabled,
  });
}
