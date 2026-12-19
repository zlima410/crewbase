export type Customer = {
  id: string;
  firstName: string;
  lastName: string;
  email: string | null;
  phone: string;
  notes: string | null;
  createdAt: string;
  updatedAt: string;
};

export type CustomerListResponse = {
  items: Customer[];
  page: number;
  pageSize: number;
  total: number;
};

export type CreateCustomerRequest = {
  firstName: string;
  lastName: string;
  email?: string | null;
  phone: string;
  notes?: string | null;
};

export type UpdateCustomerRequest = CreateCustomerRequest;

export type Property = {
  id: string;
  customerId: string;
  streetAddress: string;
  city: string;
  state: string;
  postalCode: string;
  accessNotes: string | null;
  createdAt: string;
  updatedAt: string;
};

export type CreatePropertyRequest = {
  streetAddress: string;
  city: string;
  state: string;
  postalCode: string;
  accessNotes?: string | null;
};

export type UpdatePropertyRequest = CreatePropertyRequest;

export type EstimateStatus = "Draft" | "Sent" | "Accepted" | "Rejected" | "Expired";
export type FlooringType = "SolidHardwood" | "EngineeredHardwood" | "ExistingHardwood" | "Other";
export type WorkType = "NewInstallation" | "Refinishing" | "Repair" | "ScreenAndRecoat" | "Removal";
export type InstallationMethod = "NailDown" | "GlueDown" | "Floating" | "Existing" | "Unknown";
export type FinishType = "WaterBased" | "OilBased" | "Unfinished" | "PreFinished" | "Other";

export type EstimateRoom = {
  id: string;
  name: string;
  lengthFeet: number;
  widthFeet: number;
  wastePercentage: number;
  squareFeet: number;
  billableSquareFeet: number;
  flooringType: FlooringType;
  workType: WorkType;
  installationMethod: InstallationMethod | null;
  finishType: FinishType | null;
  notes: string | null;
  laborRatePerSqFt: number;
  materialRatePerSqFt: number;
  laborCost: number;
  materialCost: number;
  roomTotal: number;
  position: number;
};

export type Estimate = {
  id: string;
  estimateNumber: string;
  status: EstimateStatus;
  customerId: string;
  customerName: string;
  propertyId: string;
  propertyAddress: string;
  createdDate: string;
  expirationDate: string | null;
  updatedAt: string;
  laborSubtotal: number;
  materialSubtotal: number;
  taxRate: number;
  tax: number;
  subtotal: number;
  total: number;
  notes: string | null;
  rooms: EstimateRoom[];
};

export type EstimateRoomInput = {
  id?: string | null;
  name: string;
  lengthFeet: number;
  widthFeet: number;
  wastePercentage: number;
  flooringType: FlooringType;
  workType: WorkType;
  installationMethod?: InstallationMethod | null;
  finishType?: FinishType | null;
  notes?: string | null;
  laborRatePerSqFt: number;
  materialRatePerSqFt: number;
};

export type CreateEstimateRequest = {
  customerId: string;
  propertyId: string;
  expirationDate?: string | null;
  taxRate: number;
  notes?: string | null;
  rooms: EstimateRoomInput[];
};

export type UpdateEstimateRequest = CreateEstimateRequest;

export type EstimateListItem = {
  id: string;
  estimateNumber: string;
  status: EstimateStatus;
  customerId: string;
  customerName: string;
  propertyAddress: string;
  total: number;
  createdDate: string;
};

export type EstimateListResponse = {
  items: EstimateListItem[];
  page: number;
  pageSize: number;
  total: number;
};

export type JobStatus = "Scheduled" | "InProgress" | "Waiting" | "Completed" | "Cancelled";

export type JobRoom = {
  id: string;
  name: string;
  squareFeet: number;
  billableSquareFeet: number;
  flooringType: FlooringType;
  workType: WorkType;
  installationMethod: InstallationMethod | null;
  finishType: FinishType | null;
  notes: string | null;
  position: number;
};

export type Job = {
  id: string;
  jobNumber: string;
  status: JobStatus;
  estimateId: string;
  customerId: string;
  customerName: string;
  customerPhone: string;
  customerEmail: string | null;
  propertyId: string;
  propertyAddress: string;
  propertyAccessNotes: string | null;
  description: string | null;
  internalNotes: string | null;
  customerNotes: string | null;
  scheduledStart: string | null;
  scheduledEnd: string | null;
  actualStart: string | null;
  actualEnd: string | null;
  createdAt: string;
  updatedAt: string;
  rooms: JobRoom[];
  /** Statuses the server will accept next, in workflow order. */
  nextStatuses: JobStatus[];
};

export type UpdateJobScheduleRequest = {
  scheduledStart: string | null;
  scheduledEnd: string | null;
};

export type JobListItem = {
  id: string;
  jobNumber: string;
  status: JobStatus;
  customerId: string;
  customerName: string;
  propertyAddress: string;
  scheduledStart: string | null;
  scheduledEnd: string | null;
  createdAt: string;
};

export type JobListResponse = {
  items: JobListItem[];
  page: number;
  pageSize: number;
  total: number;
};
export type Me = {
  userId: string;
  companyId: string;
  firstName: string;
  lastName: string;
  email: string;
  role: string;
  /** IANA zone the schedule is shown in. Null until the company is configured. */
  timeZoneId: string | null;
};

export type ScheduleItem = {
  id: string;
  jobNumber: string;
  status: JobStatus;
  customerId: string;
  customerName: string;
  propertyAddress: string;
  scheduledStart: string;
  scheduledEnd: string | null;
  workTypes: WorkType[];
};

export type ScheduleResponse = {
  from: string;
  to: string;
  timeZoneId: string;
  items: ScheduleItem[];
};

export type JobNote = {
  id: string;
  jobId: string;
  text: string;
  authorUserId: string;
  authorName: string;
  createdAt: string;
};

export type PhotoCategory =
  | "Before"
  | "Prep"
  | "Installation"
  | "Sanding"
  | "Staining"
  | "Finish"
  | "Damage"
  | "After"
  | "Other";

export type JobPhoto = {
  id: string;
  jobId: string;
  category: PhotoCategory;
  caption: string | null;
  contentType: string;
  byteSize: number;
  uploadedByUserId: string;
  uploadedByName: string;
  createdAt: string;
  /** Short-lived signed link; null if storage couldn't sign it. */
  url: string | null;
};

export type StartPhotoUploadResponse = {
  photoId: string;
  uploadUrl: string;
  contentType: string;
};
