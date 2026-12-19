import { useState, type ReactNode } from "react";
import { Link, useParams } from "react-router-dom";
import { toast } from "sonner";
import { ChevronLeft, Mail, Pencil, Phone } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import { Skeleton } from "../../components/ui/skeleton";
import { InvoiceStatusBadge } from "../../components/common/InvoiceStatusBadge";
import { useInvoice, useUpdateInvoice } from "../../api/invoices";
import { useMe } from "../../api/me";
import { formatInstant, todayIn } from "../../lib/zonedTime";
import { cn } from "../../lib/utils";
import type { Invoice } from "../../api/types";
import { InvoiceFormDialog } from "./InvoiceFormDialog";
import { InvoiceStatusActions } from "./InvoiceStatusActions";
import { dueText, formatCalendarDate, formatMoney } from "./invoiceLabels";

export function InvoiceDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { data, isLoading, isError } = useInvoice(id);

  if (isLoading) return <Skeleton className="h-64 w-full" />;
  if (isError || !data) return <p>Invoice not found.</p>;

  return <InvoiceDetail invoice={data} />;
}

/**
 * The plan's invoice screen: who, how much, when it's due, where it stands, and the
 * one button that matters most (Mark paid) at the top.
 */
function InvoiceDetail({ invoice }: { invoice: Invoice }) {
  const timeZone = useMe().data?.timeZoneId ?? null;
  const today = timeZone ? todayIn(timeZone) : null;
  const [editing, setEditing] = useState(false);
  const update = useUpdateInvoice(invoice.id);
  const editable = invoice.status !== "Paid" && invoice.status !== "Void";

  return (
    <div className="space-y-6">
      <div className="space-y-4">
        <Link
          to="/invoices"
          className="text-muted-foreground hover:text-foreground inline-flex items-center gap-1 text-sm"
        >
          <ChevronLeft className="size-4" aria-hidden />
          Invoices
        </Link>

        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="min-w-0 space-y-1">
            <div className="flex flex-wrap items-center gap-2">
              <span className="text-muted-foreground text-sm font-medium">Invoice {invoice.invoiceNumber}</span>
              <InvoiceStatusBadge status={invoice.status} isOverdue={invoice.isOverdue} />
            </div>
            <h1 className="text-2xl font-semibold tracking-tight">{invoice.customerName}</h1>
            <p className="text-muted-foreground truncate">{invoice.propertyAddress}</p>
          </div>
          {editable && (
            <Button variant="outline" size="sm" onClick={() => setEditing(true)}>
              <Pencil className="size-4" aria-hidden />
              Edit
            </Button>
          )}
        </div>

        <div className="grid grid-cols-2 gap-3 sm:max-w-xl sm:grid-cols-3">
          <Figure label="Amount" value={formatMoney(invoice.amount)} />
          <Figure
            label="Balance due"
            value={formatMoney(invoice.balanceDue)}
            emphasis={invoice.isOverdue ? "danger" : invoice.balanceDue === 0 ? "muted" : undefined}
          />
          <Figure
            label={invoice.status === "Paid" ? "Paid" : "Due"}
            value={formatCalendarDate(invoice.status === "Paid" ? invoice.paidDate : invoice.dueDate)}
            hint={invoice.status === "Paid" ? undefined : dueText(invoice.status, invoice.dueDate, today)}
            emphasis={invoice.isOverdue ? "danger" : undefined}
            className="col-span-2 sm:col-span-1"
          />
        </div>

        <InvoiceStatusActions invoice={invoice} today={today} />
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle>Details</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <Info label="Job">
              <Link to={`/jobs/${invoice.jobId}`} className="text-primary hover:underline">
                {invoice.jobNumber}
              </Link>
            </Info>
            {invoice.amountPaid > 0 && invoice.status !== "Paid" && (
              <Info label="Paid so far" value={formatMoney(invoice.amountPaid)} />
            )}
            <Info label="Due date" value={formatCalendarDate(invoice.dueDate)} />
            <Info label="Sent" value={formatInstant(invoice.sentAt, timeZone, "Not sent")} />
            <Info label="Paid on" value={formatCalendarDate(invoice.paidDate)} />
            <Info label="Created" value={formatInstant(invoice.createdAt, timeZone)} />
            <Info label="Notes" value={invoice.notes ?? "—"} />
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Customer</CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <Info label="Name">
              <Link to={`/customers/${invoice.customerId}`} className="text-primary hover:underline">
                {invoice.customerName}
              </Link>
            </Info>
            <Info label="Phone">
              <a href={`tel:${invoice.customerPhone}`} className="inline-flex items-center gap-1 hover:underline">
                <Phone className="size-3.5 shrink-0" aria-hidden />
                {invoice.customerPhone}
              </a>
            </Info>
            <Info label="Email">
              {invoice.customerEmail ? (
                <a
                  href={`mailto:${invoice.customerEmail}`}
                  className="inline-flex items-center gap-1 break-all hover:underline"
                >
                  <Mail className="size-3.5 shrink-0" aria-hidden />
                  {invoice.customerEmail}
                </a>
              ) : (
                "—"
              )}
            </Info>
            <Info label="Property" value={invoice.propertyAddress} />
          </CardContent>
        </Card>
      </div>

      <InvoiceFormDialog
        open={editing}
        onOpenChange={setEditing}
        title={`Edit ${invoice.invoiceNumber}`}
        description="Change the amount, due date or notes. A paid or void invoice can't be edited."
        submitLabel="Save"
        pending={update.isPending}
        initial={{ amount: invoice.amount.toFixed(2), dueDate: invoice.dueDate, notes: invoice.notes ?? "" }}
        onSubmit={async (request) => {
          await update.mutateAsync(request);
          toast.success("Invoice saved");
          setEditing(false);
        }}
      />
    </div>
  );
}

function Figure({
  label,
  value,
  hint,
  emphasis,
  className,
}: {
  label: string;
  value: string;
  hint?: string;
  emphasis?: "danger" | "muted";
  className?: string;
}) {
  return (
    <div className={cn("bg-card rounded-lg border p-3", className)}>
      <span className="text-muted-foreground text-xs">{label}</span>
      <span
        className={cn(
          "block text-xl font-semibold tabular-nums",
          emphasis === "danger" && "text-red-700 dark:text-red-400",
          emphasis === "muted" && "text-muted-foreground",
        )}
      >
        {value}
      </span>
      {hint && (
        <span className={cn("text-xs", emphasis === "danger" ? "text-red-700 dark:text-red-400" : "text-muted-foreground")}>
          {hint}
        </span>
      )}
    </div>
  );
}

function Info({ label, value, children }: { label: string; value?: string; children?: ReactNode }) {
  return (
    <div className="grid grid-cols-[6.5rem_1fr] gap-3 text-sm">
      <span className="text-muted-foreground">{label}</span>
      <span className="min-w-0 whitespace-pre-wrap break-words">{children ?? value}</span>
    </div>
  );
}
