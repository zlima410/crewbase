import { Link, useParams } from "react-router-dom";
import { useState, type ReactNode } from "react";
import { CalendarClock, ChevronLeft, MapPin, Phone, Mail } from "lucide-react";
import { Button } from "../../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../../components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "../../components/ui/table";
import { Skeleton } from "../../components/ui/skeleton";
import { StatusBadge } from "../../components/common/StatusBadge";
import { useJob } from "../../api/jobs";
import { useMe } from "../../api/me";
import { formatInstant } from "../../lib/zonedTime";
import { JobScheduleDialog } from "./JobScheduleDialog";
import { JobStatusActions } from "./JobStatusActions";
import { JobNotesSection } from "./JobNotesSection";
import { JobPhotosSection } from "./JobPhotosSection";
import { JobInvoiceCard } from "../invoices/JobInvoiceCard";
import { workTypeLabel } from "./jobLabels";
import type {
  FinishType,
  FlooringType,
  InstallationMethod,
  Job,
  JobRoom,
} from "../../api/types";

function flooringLabel(value: FlooringType): string {
  switch (value) {
    case "SolidHardwood":
      return "Solid hardwood";
    case "EngineeredHardwood":
      return "Engineered hardwood";
    case "ExistingHardwood":
      return "Existing hardwood";
    default:
      return value;
  }
}

function installationLabel(value: InstallationMethod | null): string {
  switch (value) {
    case "NailDown":
      return "Nail down";
    case "GlueDown":
      return "Glue down";
    case "Floating":
      return "Floating";
    case "Existing":
      return "Existing floor";
    case "Unknown":
      return "Unknown";
    default:
      return "Not specified";
  }
}

function finishLabel(value: FinishType | null): string {
  switch (value) {
    case "WaterBased":
      return "Water based";
    case "OilBased":
      return "Oil based";
    case "Unfinished":
      return "Unfinished";
    case "PreFinished":
      return "Pre-finished";
    case "Other":
      return "Other";
    default:
      return "Not specified";
  }
}

function formatSqFt(value: number): string {
  return `${value.toLocaleString(undefined, { maximumFractionDigits: 2 })} sq ft`;
}

export function JobDetailPage() {
  const { id } = useParams<{ id: string }>();
  const { data, isLoading, isError } = useJob(id);

  if (isLoading) return <Skeleton className="h-64 w-full" />;
  if (isError || !data) return <p>Job not found.</p>;

  return <JobDetail job={data} />;
}

/** Opens Apple Maps on an iPhone and Google/Apple web maps elsewhere. */
function mapsUrl(address: string): string {
  return `https://maps.apple.com/?q=${encodeURIComponent(address)}`;
}

/**
 * Laid out for the crew first: who, where, and the next action at the top; notes
 * and photos next; reference detail after. On desktop the reference detail moves
 * to a side column.
 */
function JobDetail({ job }: { job: Job }) {
  const rooms = [...job.rooms].sort((a, b) => a.position - b.position);
  const { data: me } = useMe();
  const timeZone = me?.timeZoneId ?? null;
  const [scheduling, setScheduling] = useState(false);
  const isOpen = job.status !== "Completed" && job.status !== "Cancelled";
  const formatDate = (value: string | null) => formatInstant(value, timeZone);
  const totalSqFt = rooms.reduce((sum, r) => sum + r.billableSquareFeet, 0);
  const work = [...new Set(rooms.map((r) => workTypeLabel(r.workType)))].join(", ");

  return (
    <div className="space-y-6">
      <div className="space-y-4">
        <Link
          to="/jobs"
          className="text-muted-foreground hover:text-foreground inline-flex items-center gap-1 text-sm"
        >
          <ChevronLeft className="size-4" aria-hidden />
          Jobs
        </Link>

        <div className="flex flex-wrap items-start justify-between gap-3">
          <div className="min-w-0 space-y-1">
            <div className="flex flex-wrap items-center gap-2">
              <span className="text-muted-foreground text-sm font-medium">{job.jobNumber}</span>
              <StatusBadge status={job.status} />
            </div>
            <h1 className="text-2xl font-semibold tracking-tight">{job.customerName}</h1>
            {work && <p className="text-muted-foreground">{work}{totalSqFt > 0 && ` · ${formatSqFt(totalSqFt)}`}</p>}
          </div>
          <Button variant="outline" size="sm" asChild className="hidden sm:inline-flex">
            <Link to={`/estimates/${job.estimateId}/edit`}>View estimate</Link>
          </Button>
        </div>

        <div className="grid gap-2 sm:flex sm:flex-wrap">
          <Button variant="outline" asChild className="h-11 justify-start sm:h-9">
            <a href={mapsUrl(job.propertyAddress)} target="_blank" rel="noreferrer">
              <MapPin className="size-4" aria-hidden />
              <span className="truncate">{job.propertyAddress}</span>
            </a>
          </Button>
          <Button variant="outline" asChild className="h-11 justify-start sm:h-9">
            <a href={`tel:${job.customerPhone}`}>
              <Phone className="size-4" aria-hidden />
              {job.customerPhone}
            </a>
          </Button>
        </div>

        {job.propertyAccessNotes && (
          <p className="bg-accent text-accent-foreground rounded-md px-3 py-2 text-sm">
            <span className="font-medium">Access:</span> {job.propertyAccessNotes}
          </p>
        )}

        <JobStatusActions job={job} />
        {/* Once a job is complete, billing is the next step, so it takes the actions' spot. */}
        <JobInvoiceCard job={job} timeZone={timeZone} />
      </div>

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_20rem]">
        <div className="min-w-0 space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>Notes</CardTitle>
            </CardHeader>
            <CardContent>
              <JobNotesSection jobId={job.id} timeZone={timeZone} />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Photos</CardTitle>
            </CardHeader>
            <CardContent>
              <JobPhotosSection jobId={job.id} timeZone={timeZone} canUpload={job.status !== "Cancelled"} />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Rooms</CardTitle>
            </CardHeader>
            <CardContent>
              {rooms.length === 0 ? (
                <p className="text-muted-foreground text-sm">No rooms on this job.</p>
              ) : (
                <>
                  <RoomCards rooms={rooms} />
                  <RoomsTable rooms={rooms} />
                </>
              )}
            </CardContent>
          </Card>
        </div>

        <div className="space-y-6">
          <Card>
            <CardHeader className="flex flex-row items-center justify-between gap-4">
              <CardTitle>Schedule</CardTitle>
              {isOpen && timeZone && (
                <Button variant="outline" size="sm" onClick={() => setScheduling(true)}>
                  <CalendarClock className="size-4" aria-hidden />
                  {job.scheduledStart ? "Edit" : "Set dates"}
                </Button>
              )}
            </CardHeader>
            <CardContent className="space-y-3">
              {me && !timeZone && (
                <p className="text-destructive text-sm">
                  Your company has no time zone set, so job dates can't be scheduled yet.
                </p>
              )}
              <Info label="Start" value={formatDate(job.scheduledStart)} />
              <Info label="End" value={formatDate(job.scheduledEnd)} />
              <Info label="Started" value={formatDate(job.actualStart)} />
              <Info label="Finished" value={formatDate(job.actualEnd)} />
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Customer</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              <Info label="Name">
                <Link to={`/customers/${job.customerId}`} className="text-primary hover:underline">
                  {job.customerName}
                </Link>
              </Info>
              <Info label="Phone">
                <a href={`tel:${job.customerPhone}`} className="hover:underline">
                  {job.customerPhone}
                </a>
              </Info>
              <Info label="Email">
                {job.customerEmail ? (
                  <a href={`mailto:${job.customerEmail}`} className="inline-flex items-center gap-1 break-all hover:underline">
                    <Mail className="size-3.5 shrink-0" aria-hidden />
                    {job.customerEmail}
                  </a>
                ) : (
                  "—"
                )}
              </Info>
            </CardContent>
          </Card>

          <Card>
            <CardHeader>
              <CardTitle>Details</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              <Info label="Description" value={job.description ?? "—"} />
              <Info label="Internal" value={job.internalNotes ?? "—"} />
              <Info label="For customer" value={job.customerNotes ?? "—"} />
              <Info label="Crew" value="Not assigned yet" />
              <Info label="Created" value={formatDate(job.createdAt)} />
              <Button variant="link" asChild className="h-auto p-0 sm:hidden">
                <Link to={`/estimates/${job.estimateId}/edit`}>View estimate</Link>
              </Button>
            </CardContent>
          </Card>
        </div>
      </div>

      {timeZone && (
        <JobScheduleDialog job={job} timeZone={timeZone} open={scheduling} onOpenChange={setScheduling} />
      )}
    </div>
  );
}

/** Phones get one card per room instead of an eight-column table. */
function RoomCards({ rooms }: { rooms: JobRoom[] }) {
  return (
    <ul className="divide-y md:hidden">
      {rooms.map((room) => (
        <li key={room.id} className="py-3 first:pt-0 last:pb-0">
          <div className="flex items-baseline justify-between gap-3">
            <span className="font-medium">{room.name}</span>
            <span className="text-sm">{formatSqFt(room.billableSquareFeet)}</span>
          </div>
          <p className="text-muted-foreground text-sm">
            {workTypeLabel(room.workType)} · {flooringLabel(room.flooringType)}
          </p>
          <p className="text-muted-foreground text-sm">
            {installationLabel(room.installationMethod)} · {finishLabel(room.finishType)}
          </p>
          {room.notes && <p className="mt-1 text-sm whitespace-pre-wrap">{room.notes}</p>}
        </li>
      ))}
    </ul>
  );
}

function RoomsTable({ rooms }: { rooms: JobRoom[] }) {
  return (
    <div className="hidden overflow-x-auto md:block">
      <Table>
        <TableHeader>
          <TableRow>
            <TableHead>Room</TableHead>
            <TableHead>Area</TableHead>
            <TableHead>Billable</TableHead>
            <TableHead>Work</TableHead>
            <TableHead>Flooring</TableHead>
            <TableHead>Install</TableHead>
            <TableHead>Finish</TableHead>
            <TableHead>Notes</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {rooms.map((room) => (
            <TableRow key={room.id}>
              <TableCell>{room.name}</TableCell>
              <TableCell>{formatSqFt(room.squareFeet)}</TableCell>
              <TableCell>{formatSqFt(room.billableSquareFeet)}</TableCell>
              <TableCell>{workTypeLabel(room.workType)}</TableCell>
              <TableCell>{flooringLabel(room.flooringType)}</TableCell>
              <TableCell>{installationLabel(room.installationMethod)}</TableCell>
              <TableCell>{finishLabel(room.finishType)}</TableCell>
              <TableCell>{room.notes ?? "—"}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </div>
  );
}

function Info({
  label,
  value,
  children,
}: {
  label: string;
  value?: string;
  children?: ReactNode;
}) {
  return (
    <div className="grid grid-cols-[6.5rem_1fr] gap-3 text-sm">
      <span className="text-muted-foreground">{label}</span>
      <span className="min-w-0 whitespace-pre-wrap break-words">{children ?? value}</span>
    </div>
  );
}
