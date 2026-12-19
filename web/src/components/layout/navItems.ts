import { CalendarDays, ClipboardList, FileText, ReceiptText, Users } from "lucide-react";

/** Ordered by how often the field and office reach for them. */
export const NAV_ITEMS = [
  { to: "/schedule", label: "Schedule", icon: CalendarDays },
  { to: "/jobs", label: "Jobs", icon: ClipboardList },
  { to: "/estimates", label: "Estimates", icon: FileText },
  { to: "/invoices", label: "Invoices", icon: ReceiptText },
  { to: "/customers", label: "Customers", icon: Users },
] as const;
