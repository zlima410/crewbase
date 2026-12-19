import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api } from "../lib/apiClient";
import type { JobNote } from "./types";

export const jobNoteKeys = {
  list: (jobId: string) => ["jobs", "detail", jobId, "notes"] as const,
};

export function useJobNotes(jobId: string) {
  return useQuery({
    queryKey: jobNoteKeys.list(jobId),
    queryFn: () => api<JobNote[]>(`/api/v1/jobs/${jobId}/notes`),
  });
}

export function useAddJobNote(jobId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (text: string) =>
      api<JobNote>(`/api/v1/jobs/${jobId}/notes`, { method: "POST", body: JSON.stringify({ text }) }),
    onSuccess: (note) => {
      qc.setQueryData<JobNote[]>(jobNoteKeys.list(jobId), (old) => [...(old ?? []), note]);
    },
  });
}
