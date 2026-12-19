import type { JobStatus, PhotoCategory, WorkType } from "../../api/types";

export function statusLabel(status: JobStatus): string {
  return status === "InProgress" ? "In Progress" : status;
}

/**
 * Status colours follow field-service convention (Jobber, Housecall Pro): blue for
 * booked, amber for active, violet for on hold, green for done, grey for cancelled.
 */
export function statusClass(status: JobStatus): string {
  switch (status) {
    case "Scheduled":
      return "bg-sky-100 text-sky-800 dark:bg-sky-500/15 dark:text-sky-300";
    case "InProgress":
      return "bg-amber-100 text-amber-900 dark:bg-amber-500/15 dark:text-amber-300";
    case "Waiting":
      return "bg-violet-100 text-violet-800 dark:bg-violet-500/15 dark:text-violet-300";
    case "Completed":
      return "bg-emerald-100 text-emerald-800 dark:bg-emerald-500/15 dark:text-emerald-300";
    case "Cancelled":
      return "bg-zinc-200 text-zinc-700 dark:bg-zinc-500/20 dark:text-zinc-300";
    default:
      return "bg-muted text-muted-foreground";
  }
}

/** A matching left-edge accent for cards and schedule rows. */
export function statusAccent(status: JobStatus): string {
  switch (status) {
    case "Scheduled":
      return "border-l-sky-500";
    case "InProgress":
      return "border-l-amber-500";
    case "Waiting":
      return "border-l-violet-500";
    case "Completed":
      return "border-l-emerald-500";
    default:
      return "border-l-zinc-400";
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

export const PHOTO_CATEGORIES: PhotoCategory[] = [
  "Before",
  "Prep",
  "Installation",
  "Sanding",
  "Staining",
  "Finish",
  "Damage",
  "After",
  "Other",
];
