import type { InvoiceStatus } from "../../api/types";
import { cn } from "../../lib/utils";
import {
  invoiceBadgeState,
  invoiceStatusClass,
  invoiceStatusLabel,
} from "../../features/invoices/invoiceLabels";

export function InvoiceStatusBadge({
  status,
  isOverdue = false,
  className,
}: {
  status: InvoiceStatus;
  isOverdue?: boolean;
  className?: string;
}) {
  const state = invoiceBadgeState(status, isOverdue);
  return (
    <span
      className={cn(
        "inline-flex h-6 shrink-0 items-center rounded-full px-2.5 text-xs font-medium whitespace-nowrap",
        invoiceStatusClass(state),
        className,
      )}
    >
      {invoiceStatusLabel(state)}
    </span>
  );
}
