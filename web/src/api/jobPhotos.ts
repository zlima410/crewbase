import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { api } from "../lib/apiClient";
import type { JobPhoto, PhotoCategory, StartPhotoUploadResponse } from "./types";

export const jobPhotoKeys = {
  list: (jobId: string) => ["jobs", "detail", jobId, "photos"] as const,
};

export function useJobPhotos(jobId: string) {
  return useQuery({
    queryKey: jobPhotoKeys.list(jobId),
    queryFn: () => api<JobPhoto[]>(`/api/v1/jobs/${jobId}/photos`),
    // Download links are signed for an hour; refresh well before they lapse.
    staleTime: 30 * 60_000,
    refetchInterval: 45 * 60_000,
  });
}

/** PUTs bytes straight to Storage, reporting progress (fetch can't). */
function putWithProgress(
  url: string,
  body: Blob,
  contentType: string,
  onProgress: (fraction: number) => void,
): Promise<void> {
  return new Promise((resolve, reject) => {
    const xhr = new XMLHttpRequest();
    xhr.open("PUT", url);
    xhr.setRequestHeader("Content-Type", contentType);
    xhr.setRequestHeader("x-upsert", "false");
    xhr.upload.onprogress = (e) => {
      if (e.lengthComputable) onProgress(e.loaded / e.total);
    };
    xhr.onload = () =>
      xhr.status >= 200 && xhr.status < 300
        ? resolve()
        : reject(new Error(`Upload failed (${xhr.status}). Please try again.`));
    xhr.onerror = () => reject(new Error("Upload failed. Check your connection and try again."));
    xhr.send(body);
  });
}

export type PhotoUploadInput = {
  file: Blob;
  contentType: string;
  category: PhotoCategory;
  caption: string;
  onProgress?: (fraction: number) => void;
};

/** The three-step upload from ADR-010: ask for a URL, send the bytes, confirm. */
export function useUploadJobPhoto(jobId: string) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: async ({ file, contentType, category, caption, onProgress }: PhotoUploadInput) => {
      const start = await api<StartPhotoUploadResponse>(`/api/v1/jobs/${jobId}/photos`, {
        method: "POST",
        body: JSON.stringify({ contentType, byteSize: file.size, category, caption: caption || null }),
      });
      await putWithProgress(start.uploadUrl, file, start.contentType, onProgress ?? (() => {}));
      return api<JobPhoto>(`/api/v1/jobs/${jobId}/photos/${start.photoId}/complete`, { method: "POST" });
    },
    onSuccess: (photo) => {
      qc.setQueryData<JobPhoto[]>(jobPhotoKeys.list(jobId), (old) => [...(old ?? []), photo]);
    },
  });
}
