import { useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { AlertTriangle, Wallet } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Input } from "../../components/ui/input";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "../../components/ui/table";
import { Skeleton } from "../../components/ui/skeleton";
import { InvoiceStatusBadge } from "../../components/common/InvoiceStatusBadge";
import { useInvoices, type InvoiceListQuery } from "../../api/invoices";
import { useMe } from "../../api/me";
import { useDebouncedValue } from "../../lib/useDebouncedValue";
import { todayIn } from "../../lib/zonedTime";
import { cn } from "../../lib/utils";
import type { InvoiceListItem, InvoiceSummary } from "../../api/types";
import {
  dueText,
  formatCalendarDate,
  formatMoney,
  invoiceBadgeState,
  invoiceStatusAccent,
} from "./invoiceLabels";

const PAGE_SIZE = 25;

/** Chips map onto either the API's filter or a single status. */
const FILTERS = [
  { value: "all", label: "All", query: {} },
  { value: "outstanding", label: "Outstanding", query: { filter: "Outstanding" } },
  { value: "overdue", label: "Overdue", query: { filter: "Overdue" } },
  { value: "draft", label: "Draft", query: { status: "Draft" } },
  { value: "paid", label: "Paid", query: { status: "Paid" } },
  { value: "void", label: "Void", query: { status: "Void" } },
] as const satisfies ReadonlyArray<{
  value: string;
  label: string;
  query: Pick<InvoiceListQuery, "status" | "filter">;
}>;

type FilterValue = (typeof FILTERS)[number]["value"];

function emptyCopy(filter: FilterValue, searching: boolean): string {
  if (searching) return "No invoices match this search.";
  switch (filter) {
    case "outstanding":
      return "Nothing outstanding. Every sent invoice is paid.";
    case "overdue":
      return "Nothing overdue.";
    case "all":
      return "No invoices yet. Create one from a completed job.";
    default:
      return `No ${filter} invoices.`;
  }
}

export function InvoicesListPage() {
  const [params, setParams] = useSearchParams();
  const page = Math.max(1, Number(params.get("page") ?? 1));
  const filterParam = params.get("filter");
  const filter = FILTERS.find((f) => f.value === filterParam) ?? FILTERS[0];

  const [search, setSearch] = useState(params.get("search") ?? "");
  const debounced = useDebouncedValue(search, 250);

  const { data, isLoading, isFetching } = useInvoices({
    page,
    pageSize: PAGE_SIZE,
    search: debounced || undefined,
    ...filter.query,
  });

  const updateParams = (next: { page?: number; filter?: FilterValue; search?: string }) => {
    const nextParams: Record<string, string> = { page: String(next.page ?? page) };
    const filterValue = next.filter ?? filter.value;
    const searchValue = next.search ?? search;
    if (filterValue !== "all") nextParams.filter = filterValue;
    if (searchValue) nextParams.search = searchValue;
    setParams(nextParams, { replace: true });
  };

  const total = data?.total ?? 0;
  const lastPage = Math.max(1, Math.ceil(total / PAGE_SIZE));

  return (
    <div className="space-y-4">
      <SummaryTiles summary={data?.summary} onPick={(value) => updateParams({ page: 1, filter: value })} />

      <Card>
        <CardHeader className="gap-4">
          <CardTitle>Invoices</CardTitle>
          <Input
            type="search"
            placeholder="Search invoice #, job #, customer…"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              updateParams({ page: 1, search: e.target.value });
            }}
            className="w-full sm:w-80"
          />
          <div className="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1">
            {FILTERS.map((option) => (
              <Button
                key={option.value}
                type="button"
                size="sm"
                variant={filter.value === option.value ? "default" : "outline"}
                className="shrink-0 rounded-full"
                onClick={() => updateParams({ page: 1, filter: option.value })}
              >
                {option.label}
              </Button>
            ))}
          </div>
        </CardHeader>
        <CardContent>
          {isLoading ? (
            <Skeleton className="h-64 w-full" />
          ) : total === 0 ? (
            <p className="text-muted-foreground py-8 text-center">{emptyCopy(filter.value, Boolean(debounced))}</p>
          ) : (
            <InvoicesTable items={data!.items} />
          )}

          <div className="mt-4 flex flex-wrap items-center justify-between gap-2 text-sm">
            <span className="text-muted-foreground">
              {total} invoice{total === 1 ? "" : "s"}
              {isFetching && " · updating…"}
            </span>
            {lastPage > 1 && (
              <div className="flex items-center gap-2">
                <Button variant="outline" size="sm" disabled={page <= 1} onClick={() => updateParams({ page: page - 1 })}>
                  Previous
                </Button>
                <span>
                  Page {page} of {lastPage}
                </span>
                <Button
                  variant="outline"
                  size="sm"
                  disabled={page >= lastPage}
                  onClick={() => updateParams({ page: page + 1 })}
                >
                  Next
                </Button>
              </div>
            )}
          </div>
        </CardContent>
      </Card>
    </div>
  );
}

/** The two numbers an owner checks first: what's owed, and what's late. */
function SummaryTiles({
  summary,
  onPick,
}: {
  summary: InvoiceSummary | undefined;
  onPick: (filter: FilterValue) => void;
}) {
  return (
    <div className="grid grid-cols-2 gap-3 sm:max-w-xl">
      <button
        type="button"
        onClick={() => onPick("outstanding")}
        className="bg-card hover:bg-muted/50 rounded-lg border p-4 text-left"
      >
        <span className="text-muted-foreground flex items-center gap-1.5 text-sm">
          <Wallet className="size-4" aria-hidden />
          Outstanding
        </span>
        <span className="mt-1 block text-2xl font-semibold tabular-nums">
          {summary ? formatMoney(summary.outstandingBalance) : "—"}
        </span>
        <span className="text-muted-foreground text-xs">
          {summary ? `${summary.outstandingCount} invoice${summary.outstandingCount === 1 ? "" : "s"}` : " "}
        </span>
      </button>
      <button
        type="button"
        onClick={() => onPick("overdue")}
        className={cn(
          "bg-card hover:bg-muted/50 rounded-lg border p-4 text-left",
          summary && summary.overdueCount > 0 && "border-red-300 dark:border-red-500/40",
        )}
      >
        <span className="text-muted-foreground flex items-center gap-1.5 text-sm">
          <AlertTriangle className="size-4" aria-hidden />
          Overdue
        </span>
        <span
          className={cn(
            "mt-1 block text-2xl font-semibold tabular-nums",
            summary && summary.overdueCount > 0 && "text-red-700 dark:text-red-400",
          )}
        >
          {summary ? formatMoney(summary.overdueBalance) : "—"}
        </span>
        <span className="text-muted-foreground text-xs">
          {summary ? `${summary.overdueCount} invoice${summary.overdueCount === 1 ? "" : "s"}` : " "}
        </span>
      </button>
    </div>
  );
}

function InvoicesTable({ items }: { items: InvoiceListItem[] }) {
  const timeZone = useMe().data?.timeZoneId;
  const today = timeZone ? todayIn(timeZone) : null;
  const navigate = useNavigate();

  return (
    <>
      {/* Phones: tappable cards. Wider screens: the table. */}
      <ul className="space-y-2 md:hidden">
        {items.map((invoice) => (
          <li key={invoice.id}>
            <Link
              to={`/invoices/${invoice.id}`}
              className={cn(
                "bg-card hover:bg-muted/50 block rounded-md border border-l-4 p-3",
                invoiceStatusAccent(invoiceBadgeState(invoice.status, invoice.isOverdue)),
              )}
            >
              <div className="flex items-start justify-between gap-2">
                <span className="font-medium">{invoice.customerName}</span>
                <span className="font-semibold tabular-nums">{formatMoney(invoice.balanceDue || invoice.amount)}</span>
              </div>
              <div className="mt-1 flex items-center justify-between gap-2">
                <span className="text-muted-foreground text-xs">
                  {invoice.invoiceNumber} · {dueText(invoice.status, invoice.dueDate, today)}
                </span>
                <InvoiceStatusBadge status={invoice.status} isOverdue={invoice.isOverdue} />
              </div>
            </Link>
          </li>
        ))}
      </ul>
      <div className="hidden md:block">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Number</TableHead>
              <TableHead>Customer</TableHead>
              <TableHead>Job</TableHead>
              <TableHead>Due</TableHead>
              <TableHead>Status</TableHead>
              <TableHead className="text-right">Amount</TableHead>
              <TableHead className="text-right">Balance</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((invoice) => (
              <TableRow
                key={invoice.id}
                className="cursor-pointer"
                onClick={() => navigate(`/invoices/${invoice.id}`)}
              >
                <TableCell>
                  <Link
                    to={`/invoices/${invoice.id}`}
                    className="hover:underline"
                    onClick={(e) => e.stopPropagation()}
                  >
                    {invoice.invoiceNumber}
                  </Link>
                </TableCell>
                <TableCell>{invoice.customerName}</TableCell>
                <TableCell className="text-muted-foreground">{invoice.jobNumber}</TableCell>
                <TableCell>
                  <span className={cn(invoice.isOverdue && "text-red-700 dark:text-red-400")}>
                    {formatCalendarDate(invoice.dueDate)}
                  </span>
                </TableCell>
                <TableCell>
                  <InvoiceStatusBadge status={invoice.status} isOverdue={invoice.isOverdue} />
                </TableCell>
                <TableCell className="text-right tabular-nums">{formatMoney(invoice.amount)}</TableCell>
                <TableCell className="text-right font-medium tabular-nums">{formatMoney(invoice.balanceDue)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
    </>
  );
}
