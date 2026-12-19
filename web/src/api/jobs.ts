import { useMutation, useQuery, useQueryClient, keepPreviousData } from "@tanstack/react-query";
import { api } from "../lib/apiClient";
import { scheduleKeys } from "./schedule";
import type { Job, JobListResponse, JobStatus, UpdateJobScheduleRequest } from "./types";

export const jobKeys = {
  all: ["jobs"] as const,
  list: (page: number, size: number, status?: JobStatus, search?: string) =>
    [...jobKeys.all, "list", { page, size, status, search }] as const,
  detail: (id: string) => [...jobKeys.all, "detail", id] as const,
};

export function useJobs(
  page: number,
  pageSize: number,
  status?: JobStatus,
  search?: string,
  enabled = true,
) {
  return useQuery({
    queryKey: jobKeys.list(page, pageSize, status, search),
    queryFn: () => {
      const qs = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
      if (status) qs.set("status", status);
      if (search) qs.set("search", search);
      return api<JobListResponse>(`/api/v1/jobs?${qs}`);
    },
    placeholderData: keepPreviousData,
    enabled,
  });
}

export function useJob(id: string | undefined) {
  return useQuery({
    queryKey: id ? jobKeys.detail(id) : ["jobs", "detail", "disabled"],
    queryFn: () => api<Job>(`/api/v1/jobs/${id}`),
    enabled: !!id,
  });
}

export function useUpdateJobSchedule(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (body: UpdateJobScheduleRequest) =>
      api<Job>(`/api/v1/jobs/${id}/schedule`, { method: "PATCH", body: JSON.stringify(body) }),
    onSuccess: (job) => {
      qc.setQueryData(jobKeys.detail(id), job);
      qc.invalidateQueries({ queryKey: jobKeys.all });
      qc.invalidateQueries({ queryKey: scheduleKeys.all });
    },
  });
}

export function useUpdateJobStatus(id: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: (status: JobStatus) =>
      api<Job>(`/api/v1/jobs/${id}/status`, { method: "PATCH", body: JSON.stringify({ status }) }),
    onSuccess: (job) => {
      qc.setQueryData(jobKeys.detail(id), job);
      qc.invalidateQueries({ queryKey: jobKeys.all });
      qc.invalidateQueries({ queryKey: scheduleKeys.all });
    },
  });
}
