import { useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router-dom";
import { Button } from "../../components/ui/button";
import { Input } from "../../components/ui/input";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "../../components/ui/table";
import { Skeleton } from "../../components/ui/skeleton";
import { useJobs } from "../../api/jobs";
import { useMe } from "../../api/me";
import { StatusBadge } from "../../components/common/StatusBadge";
import { cn } from "../../lib/utils";
import { statusAccent } from "./jobLabels";
import { useDebouncedValue } from "../../lib/useDebouncedValue";
import type { JobListItem, JobStatus } from "../../api/types";

const PAGE_SIZE = 25;
const BOARD_SIZE = 10;

const STATUS_FILTERS: Array<{ value: "all" | JobStatus; label: string }> = [
  { value: "all", label: "All" },
  { value: "Scheduled", label: "Scheduled" },
  { value: "InProgress", label: "In Progress" },
  { value: "Completed", label: "Completed" },
  { value: "Waiting", label: "Waiting" },
  { value: "Cancelled", label: "Cancelled" },
];

function statusLabel(status: JobStatus): string {
  return status === "InProgress" ? "In Progress" : status;
}

// Dates are shown in the company's zone so a late-evening job doesn't land on the
// wrong day for someone viewing from elsewhere (ADR-012).
function formatDate(value: string | null, timeZone: string | null | undefined): string {
  if (!value) return "—";
  return new Date(value).toLocaleDateString(undefined, { timeZone: timeZone ?? undefined });
}

function emptyCopy(status: JobStatus, searching: boolean): string {
  if (searching) return `No ${statusLabel(status).toLowerCase()} jobs match this search.`;
  switch (status) {
    case "Scheduled":
      return "No scheduled jobs.";
    case "InProgress":
      return "No jobs in progress.";
    case "Completed":
      return "No completed jobs.";
    default:
      return `No ${statusLabel(status).toLowerCase()} jobs.`;
  }
}

export function JobsListPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") ?? 1);
  const statusParam = params.get("status");
  const status = STATUS_FILTERS.some((o) => o.value === statusParam && o.value !== "all")
    ? (statusParam as JobStatus)
    : undefined;

  const [search, setSearch] = useState(params.get("search") ?? "");
  const debounced = useDebouncedValue(search, 250);
  const isAll = !status;

  const scheduled = useJobs(1, BOARD_SIZE, "Scheduled", debounced, isAll);
  const inProgress = useJobs(1, BOARD_SIZE, "InProgress", debounced, isAll);
  const completed = useJobs(1, BOARD_SIZE, "Completed", debounced, isAll);
  const waiting = useJobs(1, BOARD_SIZE, "Waiting", debounced, isAll);
  const cancelled = useJobs(1, BOARD_SIZE, "Cancelled", debounced, isAll);
  const filtered = useJobs(page, PAGE_SIZE, status, debounced, !isAll);

  const updateParams = (next: { page?: number; status?: "all" | JobStatus; search?: string }) => {
    const pageValue = String(next.page ?? page);
    const statusValue = next.status ?? status ?? "all";
    const searchValue = next.search ?? search;
    const nextParams: Record<string, string> = { page: pageValue };
    if (statusValue !== "all") nextParams.status = statusValue;
    if (searchValue) nextParams.search = searchValue;
    setParams(nextParams, { replace: true });
  };

  const board = [
    { status: "Scheduled" as const, query: scheduled },
    { status: "InProgress" as const, query: inProgress },
    { status: "Completed" as const, query: completed },
  ];
  const extras = [
    { status: "Waiting" as const, query: waiting },
    { status: "Cancelled" as const, query: cancelled },
  ].filter((section) => (section.query.data?.total ?? 0) > 0);

  const loading = isAll
    ? scheduled.isLoading || inProgress.isLoading || completed.isLoading || waiting.isLoading || cancelled.isLoading
    : filtered.isLoading;
  const fetching = isAll
    ? scheduled.isFetching || inProgress.isFetching || completed.isFetching || waiting.isFetching || cancelled.isFetching
    : filtered.isFetching;

  const filteredTotal = filtered.data?.total ?? 0;
  const lastPage = Math.max(1, Math.ceil(filteredTotal / PAGE_SIZE));
  const boardTotal =
    (scheduled.data?.total ?? 0) +
    (inProgress.data?.total ?? 0) +
    (completed.data?.total ?? 0) +
    (waiting.data?.total ?? 0) +
    (cancelled.data?.total ?? 0);

  return (
    <Card>
      <CardHeader className="gap-4">
        <CardTitle>Jobs</CardTitle>
        <Input
          type="search"
          placeholder="Search job #, customer, address…"
          value={search}
          onChange={(e) => {
            setSearch(e.target.value);
            updateParams({ page: 1, search: e.target.value });
          }}
          className="w-full sm:w-80"
        />
        <div className="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1">
          {STATUS_FILTERS.map((option) => {
            const selected = (status ?? "all") === option.value;
            return (
              <Button
                key={option.value}
                type="button"
                size="sm"
                variant={selected ? "default" : "outline"}
                className="shrink-0 rounded-full"
                onClick={() => updateParams({ page: 1, status: option.value })}
              >
                {option.label}
              </Button>
            );
          })}
        </div>
      </CardHeader>
      <CardContent>
        {loading ? (
          <Skeleton className="h-64 w-full" />
        ) : isAll ? (
          boardTotal === 0 && debounced ? (
            <p className="text-muted-foreground py-8 text-center">No jobs match this search.</p>
          ) : (
            <div className="space-y-8">
              {[...board, ...extras].map((section) => (
                <JobSection
                  key={section.status}
                  status={section.status}
                  items={section.query.data?.items ?? []}
                  total={section.query.data?.total ?? 0}
                  searching={Boolean(debounced)}
                  onViewAll={() => updateParams({ page: 1, status: section.status })}
                />
              ))}
            </div>
          )
        ) : filteredTotal === 0 ? (
          <p className="text-muted-foreground py-8 text-center">
            {debounced ? "No jobs match this search." : emptyCopy(status, false)}
          </p>
        ) : (
          <JobsTable items={filtered.data!.items} />
        )}

        {!isAll && (
          <div className="mt-4 flex flex-wrap items-center justify-between gap-2 text-sm">
            <span className="text-muted-foreground">
              {filteredTotal} job{filteredTotal === 1 ? "" : "s"}
              {fetching && " · updating…"}
            </span>
            <div className="flex items-center gap-2">
              <Button
                variant="outline"
                size="sm"
                disabled={page <= 1}
                onClick={() => updateParams({ page: page - 1 })}
              >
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
          </div>
        )}

        {isAll && (
          <div className="mt-4 text-sm text-muted-foreground">
            {boardTotal} job{boardTotal === 1 ? "" : "s"}
            {fetching && " · updating…"}
          </div>
        )}
      </CardContent>
    </Card>
  );
}

function JobSection({
  status,
  items,
  total,
  searching,
  onViewAll,
}: {
  status: JobStatus;
  items: JobListItem[];
  total: number;
  searching: boolean;
  onViewAll: () => void;
}) {
  return (
    <section>
      <div className="mb-3 flex items-center justify-between gap-2">
        <h2 className="font-medium">
          {statusLabel(status)}
          <span className="text-muted-foreground font-normal"> · {total}</span>
        </h2>
        {total > items.length && (
          <Button type="button" variant="ghost" size="sm" onClick={onViewAll}>
            View all
          </Button>
        )}
      </div>
      {items.length === 0 ? (
        <p className="text-muted-foreground py-4 text-sm">{emptyCopy(status, searching)}</p>
      ) : (
        <JobsTable items={items} />
      )}
    </section>
  );
}

function JobsTable({ items }: { items: JobListItem[] }) {
  const timeZone = useMe().data?.timeZoneId;
  const navigate = useNavigate();

  return (
    <>
    {/* Phones: tappable cards. Wider screens: the table. */}
    <ul className="space-y-2 md:hidden">
      {items.map((job) => (
        <li key={job.id}>
          <Link
            to={`/jobs/${job.id}`}
            className={cn("bg-card hover:bg-muted/50 block rounded-md border border-l-4 p-3", statusAccent(job.status))}
          >
            <div className="flex items-start justify-between gap-2">
              <span className="font-medium">{job.customerName}</span>
              <StatusBadge status={job.status} />
            </div>
            <p className="text-muted-foreground truncate text-sm">{job.propertyAddress}</p>
            <p className="text-muted-foreground text-xs">
              {job.jobNumber} · {job.scheduledStart ? formatDate(job.scheduledStart, timeZone) : "Not scheduled"}
            </p>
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
          <TableHead>Property</TableHead>
          <TableHead>Scheduled</TableHead>
          <TableHead>Created</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {items.map((job) => (
          <TableRow
            key={job.id}
            className="cursor-pointer"
            onClick={() => navigate(`/jobs/${job.id}`)}
          >
            <TableCell>
              <Link
                to={`/jobs/${job.id}`}
                className="hover:underline"
                onClick={(e) => e.stopPropagation()}
              >
                {job.jobNumber}
              </Link>
            </TableCell>
            <TableCell>{job.customerName}</TableCell>
            <TableCell>{job.propertyAddress}</TableCell>
            <TableCell>{formatDate(job.scheduledStart, timeZone)}</TableCell>
            <TableCell>{formatDate(job.createdAt, timeZone)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
    </div>
    </>
  );
}
