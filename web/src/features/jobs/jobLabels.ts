import type { JobStatus, WorkType } from "../../api/types";

export function statusLabel(status: JobStatus): string {
  return status === "InProgress" ? "In Progress" : status;
}

export function statusVariant(status: JobStatus): "default" | "secondary" | "outline" | "destructive" {
  switch (status) {
    case "Scheduled":
      return "outline";
    case "InProgress":
      return "default";
    case "Waiting":
      return "secondary";
    case "Completed":
      return "secondary";
    case "Cancelled":
      return "destructive";
    default:
      return "secondary";
  }
}

export function workTypeLabel(value: WorkType): string {
  switch (value) {
    case "NewInstallation":
      return "New installation";
    case "ScreenAndRecoat":
      return "Screen & recoat";
    default:
      return value;
  }
}
