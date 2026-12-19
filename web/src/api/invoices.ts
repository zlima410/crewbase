import { keepPreviousData, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api, ApiError } from "../lib/apiClient";
import type {
  CreateInvoiceRequest,
  Invoice,
  InvoiceListFilter,
  InvoiceListResponse,
  InvoiceStatus,
  UpdateInvoiceRequest,
  UpdateInvoiceStatusRequest,
} from "./types";

export type InvoiceListQuery = {
  page: number;
  pageSize: number;
  status?: InvoiceStatus;
  filter?: InvoiceListFilter;
  search?: string;
};

export const invoiceKeys = {
  all: ["invoices"] as const,
  list: (query: InvoiceListQuery) => [...invoiceKeys.all, "list", query] as const,
  detail: (id: string) => [...invoiceKeys.all, "detail", id] as const,
  forJob: (jobId: string) => [...invoiceKeys.all, "job", jobId] as const,
};

export function useInvoices(query: InvoiceListQuery) {
  return useQuery({
    queryKey: invoiceKeys.list(query),
    queryFn: () => {
      const qs = new URLSearchParams({ page: String(query.page), pageSize: String(query.pageSize) });
      if (query.status) qs.set("status", query.status);
      if (query.filter) qs.set("filter", query.filter);
      if (query.search) qs.set("search", query.search);
      return api<InvoiceListResponse>(`/api/v1/invoices?${qs}`);
    },
    placeholderData: keepPreviousData,
  });
}

export function useInvoice(id: string | undefined) {
  return useQuery({
    queryKey: id ? invoiceKeys.detail(id) : ["invoices", "detail", "disabled"],
    queryFn: () => api<Invoice>(`/api/v1/invoices/${id}`),
    enabled: !!id,
  });
}

/** The job's invoice, or null while it has none. */
export function useJobInvoice(jobId: string, enabled = true) {
  return useQuery({
    queryKey: invoiceKeys.forJob(jobId),
    queryFn: async () => {
      try {
        return await api<Invoice>(`/api/v1/jobs/${jobId}/invoice`);
      } catch (err) {
        if (err instanceof ApiError && err.status === 404) return null;
        throw err;
      }
    },
    enabled,
  });
}

function useInvoiceCache() {
  const qc = useQueryClient();
  return (invoice: Invoice) => {
    qc.setQueryData(invoiceKeys.detail(invoice.id), invoice);
    qc.setQueryData(invoiceKeys.forJob(invoice.jobId), invoice);
    void qc.invalidateQueries({ queryKey: [...invoiceKeys.all, "list"] });
  };
}

export function useCreateInvoice(jobId: string) {
  const store = useInvoiceCache();
  return useMutation({
    mutationFn: (body: CreateInvoiceRequest) =>
      api<Invoice>(`/api/v1/jobs/${jobId}/invoice`, { method: "POST", body: JSON.stringify(body) }),
    onSuccess: store,
  });
}

export function useUpdateInvoice(id: string) {
  const store = useInvoiceCache();
  return useMutation({
    mutationFn: (body: UpdateInvoiceRequest) =>
      api<Invoice>(`/api/v1/invoices/${id}`, { method: "PUT", body: JSON.stringify(body) }),
    onSuccess: store,
  });
}

export function useUpdateInvoiceStatus(id: string) {
  const store = useInvoiceCache();
  return useMutation({
    mutationFn: (body: UpdateInvoiceStatusRequest) =>
      api<Invoice>(`/api/v1/invoices/${id}/status`, { method: "PATCH", body: JSON.stringify(body) }),
    onSuccess: store,
  });
}
