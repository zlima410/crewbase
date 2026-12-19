import { useState } from "react";
import { Link, useNavigate } from "react-router-dom";
import { toast } from "sonner";
import { ReceiptText } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import { Skeleton } from "../../components/ui/skeleton";
import { InvoiceStatusBadge } from "../../components/common/InvoiceStatusBadge";
import { useCreateInvoice, useJobInvoice } from "../../api/invoices";
import { useEstimate } from "../../api/estimates";
import { addDays, todayIn } from "../../lib/zonedTime";
import type { Job } from "../../api/types";
import { InvoiceFormDialog } from "./InvoiceFormDialog";
import { dueText, formatMoney } from "./invoiceLabels";

const DEFAULT_TERMS_DAYS = 30;

/**
 * The job's billing at a glance. Before completion there is nothing to bill; once
 * complete, the office creates the invoice here, pre-filled from the estimate.
 */
export function JobInvoiceCard({ job, timeZone }: { job: Job; timeZone: string | null }) {
  const completed = job.status === "Completed";
  const { data: invoice, isLoading } = useJobInvoice(job.id, completed);
  const [creating, setCreating] = useState(false);
  const today = timeZone ? todayIn(timeZone) : null;

  if (!completed) return null;

  return (
    <Card className="sm:max-w-md">
      <CardHeader>
        <CardTitle>Invoice</CardTitle>
      </CardHeader>
      <CardContent>
        {isLoading ? (
          <Skeleton className="h-16 w-full" />
        ) : invoice ? (
          <Link to={`/invoices/${invoice.id}`} className="hover:bg-muted/50 -m-2 block rounded-md p-2">
            <div className="flex items-center justify-between gap-2">
              <span className="font-medium">{invoice.invoiceNumber}</span>
              <InvoiceStatusBadge status={invoice.status} isOverdue={invoice.isOverdue} />
            </div>
            <div className="text-muted-foreground mt-1 flex items-center justify-between gap-2 text-sm">
              <span>{dueText(invoice.status, invoice.dueDate, today)}</span>
              <span className="text-foreground font-medium tabular-nums">
                {formatMoney(invoice.status === "Paid" ? invoice.amount : invoice.balanceDue)}
              </span>
            </div>
          </Link>
        ) : (
          <div className="space-y-3">
            <p className="text-muted-foreground text-sm">This job is complete and hasn't been invoiced yet.</p>
            <Button className="w-full" onClick={() => setCreating(true)}>
              <ReceiptText className="size-4" aria-hidden />
              Create invoice
            </Button>
          </div>
        )}
      </CardContent>
      {creating && (
        <CreateInvoiceDialog job={job} today={today} open={creating} onOpenChange={setCreating} />
      )}
    </Card>
  );
}

function CreateInvoiceDialog({
  job,
  today,
  open,
  onOpenChange,
}: {
  job: Job;
  today: string | null;
  open: boolean;
  onOpenChange: (open: boolean) => void;
}) {
  const { data: estimate, isLoading } = useEstimate(job.estimateId);
  const create = useCreateInvoice(job.id);
  const navigate = useNavigate();

  // Wait for the estimate so the amount is pre-filled rather than blank.
  if (isLoading) return null;

  return (
    <InvoiceFormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`Invoice ${job.jobNumber}`}
      description="Pre-filled from the accepted estimate. Adjust the amount for any change orders."
      submitLabel="Create invoice"
      pending={create.isPending}
      initial={{
        amount: estimate ? estimate.total.toFixed(2) : "",
        dueDate: today ? addDays(today, DEFAULT_TERMS_DAYS) : "",
        notes: "",
      }}
      onSubmit={async (request) => {
        const invoice = await create.mutateAsync(request);
        toast.success(`Invoice ${invoice.invoiceNumber} created`);
        onOpenChange(false);
        navigate(`/invoices/${invoice.id}`);
      }}
    />
  );
}
