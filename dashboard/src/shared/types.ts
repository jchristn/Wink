// Types of the Wink API. Shared by the dashboard and the mobile app, so nothing here may depend on a browser.

export type Ordering = 'CreatedAscending' | 'CreatedDescending' | 'NameAscending' | 'NameDescending';
export type ResourceType = 'All' | 'Tenant' | 'User' | 'Credential' | 'Session' | 'Role' | 'Assignment' | 'Audit' | 'RequestHistory' | 'Camera' | 'Recording' | 'Event' | 'System';
export type Operation = 'All' | 'Create' | 'Read' | 'Update' | 'Delete' | 'Write' | 'Execute' | 'Admin';
export type CameraStatus = 'Unknown' | 'Online' | 'Offline' | 'Disabled';
export type RecordingMode = 'Off' | 'Continuous' | 'Motion';
export type CameraEventType = 'Motion' | 'CameraOffline' | 'CameraOnline';

/** Values that may go in a query string. Null, undefined, and empty values are left out. */
export type Query = Record<string, string | number | boolean | Date | null | undefined>;

/** One page, as the server returns it. */
export interface EnumerationResult<T> {
  Success: boolean;
  MaxResults: number;
  Skip: number;
  ContinuationToken: string | null;
  EndOfResults: boolean;
  TotalRecords: number;
  RecordsRemaining: number;
  Objects: T[];
}

/** One page, as the apps use it. */
export interface Page<T> {
  items: T[];
  totalCount: number;
  continuationToken: string | null;
  endOfResults: boolean;
}

export interface TokenResponse {
  Token: string;
  ExpiresUtc: string;
  SessionId: string;
  TenantId: string;
  PrincipalName: string | null;
}

export interface PermissionGrant {
  RoleName: string | null;
  ResourceType: ResourceType;
  Operation: Operation;
  PermissionType: 'Permit' | 'Deny';
  Scope: 'Tenant' | 'Resource';
  ResourceId: string | null;
}

export interface Principal {
  PrincipalType: 'User' | 'Credential' | 'Administrator';
  PrincipalId: string;
  PrincipalName: string | null;
  TenantId: string;
  TenantName: string | null;
  Scheme: string;
  SessionId: string | null;
  ExpiresUtc: string | null;
  IsAdmin: boolean;
  IsTenantAdmin: boolean;
  Permissions: PermissionGrant[];
}

export interface Camera {
  Id: string;
  TenantId: string;
  Name: string;
  Location: string | null;
  Manufacturer: string | null;
  Model: string | null;
  Hostname: string | null;
  OnvifPort: number;
  Username: string | null;
  MainStreamUrl: string | null;
  SubStreamUrl: string | null;
  RecordingMode: RecordingMode;
  RetentionDays: number;
  AudioEnabled: boolean;
  MotionEnabled: boolean;
  MotionSensitivity: number;
  AnalysisEnabled: boolean;
  Status: CameraStatus;
  StatusMessage: string | null;
  LastSeenUtc: string | null;
  Active: boolean;
  CreatedUtc: string;
  LastUpdateUtc: string;
  HasPassword: boolean;
  /** Sent only. Null keeps the stored password, and an empty string clears it. */
  Password?: string | null;
}

export interface Recording {
  Id: string;
  TenantId: string;
  CameraId: string;
  StartUtc: string;
  EndUtc: string;
  DurationMs: number;
  SizeBytes: number;
  HasMotion: boolean;
  IsProtected: boolean;
}

export interface CameraEvent {
  Id: string;
  TenantId: string;
  CameraId: string;
  EventType: CameraEventType;
  StartUtc: string;
  EndUtc: string | null;
  Score: number;
  Message: string | null;
  Summary: string | null;
  SnapshotUrl: string | null;
  Acknowledged: boolean;
  AcknowledgedBy: string | null;
  AcknowledgedUtc: string | null;
}

export interface MediaLink {
  Url: string;
  ExpiresUtc: string;
  ContentType: string;
}

export interface Overview {
  CamerasTotal: number;
  CamerasOnline: number;
  CamerasOffline: number;
  EventsLast24Hours: number;
  EventsUnacknowledged: number;
  RecordingsTotal: number;
  RecordingBytes: number | null;
  FreeBytes: number | null;
}

export interface Health {
  Status: string;
  Version: string;
  StartedUtc: string;
  UptimeSeconds: number;
  FfmpegAvailable: boolean;
}

export interface SignInDetails {
  email: string;
  password: string;
  tenantId?: string | null;
}
