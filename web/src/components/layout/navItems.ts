import { CalendarDays, ClipboardList, FileText, Users } from "lucide-react";

/** Ordered by how often the field and office reach for them. */
export const NAV_ITEMS = [
  { to: "/schedule", label: "Schedule", icon: CalendarDays },
  { to: "/jobs", label: "Jobs", icon: ClipboardList },
  { to: "/estimates", label: "Estimates", icon: FileText },
  { to: "/customers", label: "Customers", icon: Users },
] as const;
