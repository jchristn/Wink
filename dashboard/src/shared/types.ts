// Types of the Wink API. Shared by the dashboard and the mobile app, so nothing here may depend on a browser.

export type Ordering = 'CreatedAscending' | 'CreatedDescending' | 'NameAscending' | 'NameDescending';
export type CameraStatus = 'Unknown' | 'Online' | 'Offline' | 'NeedsSignIn' | 'Disabled';
export type RecordingMode = 'Off' | 'Continuous' | 'Motion';
export type CameraEventType = 'Motion' | 'CameraOffline' | 'CameraOnline' | 'CameraDiscovered';
export type ClipStatus = 'Processing' | 'Ready' | 'Failed';
export type AiConnectionKind = 'Endpoint' | 'Harness';
export type AiFieldType = 'Text' | 'Url' | 'Choice' | 'Secret' | 'SecretText';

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
  PrincipalName: string | null;
}

/** Who is signed in. Anyone signed in can do everything. */
export interface Principal {
  PrincipalType: 'User' | 'Credential';
  PrincipalId: string;
  PrincipalName: string | null;
  Scheme: string;
  SessionId: string | null;
  ExpiresUtc: string | null;
  /** True while the account still has the password it was created with. Ask the person to change it. */
  PasswordIsDefault: boolean;
}

export interface Camera {
  Id: string;
  Name: string;
  Location: string | null;
  Manufacturer: string | null;
  Model: string | null;
  FirmwareVersion: string | null;
  SerialNumber: string | null;
  Hostname: string | null;
  /** A new address that the search has seen for this camera. Null when it answers at Hostname. */
  DetectedHostname: string | null;
  OnvifPort: number;
  Username: string | null;
  /** Sent only. Null or absent keeps the stored password, and an empty string clears it. */
  Password?: string | null;
  HasPassword: boolean;
  /** Address of the camera's own web page. */
  WebUrl?: string | null;
  MainStreamUrl: string | null;
  SubStreamUrl: string | null;
  RecordingMode: RecordingMode;
  AudioEnabled: boolean;
  MotionEnabled: boolean;
  MotionSensitivity: number;
  /**
   * Parts of the picture that motion detection watches: 144 characters, one per cell of a grid of 16 columns and 9 rows,
   * row by row from the top left, '1' for watched and '0' for ignored. Null watches the whole picture.
   */
  MotionZones?: string | null;
  /**
   * Hours to keep video without motion. Older video without motion near it is deleted, and video with motion stays for the
   * full retention. Null keeps all video for the full retention, and 0 keeps only video with motion.
   */
  StillRetentionHours?: number | null;
  AnalysisEnabled: boolean;
  Status: CameraStatus;
  StatusMessage: string | null;
  LastSeenUtc: string | null;
  /** Found by the search and not changed by anyone yet. Any save clears it. */
  IsNew: boolean;
  DiscoveredUtc: string | null;
  Active: boolean;
  CreatedUtc: string;
  LastUpdateUtc: string;
}

/** Absent values keep what is stored. */
export interface CameraSignIn {
  Name?: string;
  Username?: string;
  Password?: string;
}

export interface CameraStreamProfile {
  Token: string | null;
  Name: string | null;
  Codec: string | null;
  Width: number;
  Height: number;
  Url: string | null;
}

export interface OnvifProbeResult {
  Manufacturer: string | null;
  Model: string | null;
  FirmwareVersion: string | null;
  SerialNumber: string | null;
  Profiles: CameraStreamProfile[];
}

export interface StreamTestResult {
  Success: boolean;
  Message: string | null;
  VideoCodec: string | null;
  Width: number;
  Height: number;
  FramesPerSecond: number;
  AudioCodec: string | null;
}

/** State of the search for cameras on the home network. */
export interface DiscoveryStatus {
  Enabled: boolean;
  Running: boolean;
  IntervalSeconds: number;
  LastRunUtc: string | null;
  CamerasSeen: number;
  CamerasAdded: number;
  /** Networks that are searched, such as 192.168.1.0/24. */
  Networks: string[];
  /** True when the server cannot tell which network the cameras are on and needs one entered. */
  NeedsNetwork: boolean;
  Message: string | null;
}

/** A stretch of time, such as one with video. */
export interface TimeRange {
  StartUtc: string;
  EndUtc: string;
}

export interface Timeline {
  CameraId: string;
  FromUtc: string;
  ToUtc: string;
  /** Oldest and newest video of the camera, on any day. */
  OldestUtc: string | null;
  NewestUtc: string | null;
  SizeBytes: number;
  Spans: TimeRange[];
  Events: CameraEvent[];
}

/** One piece of a playback playlist. */
export interface PlaybackSpan {
  StartUtc: string;
  DurationSeconds: number;
}

/** An HLS playlist that covers part of a recording. See playback.ts for positions in it. */
export interface Playback {
  Url: string;
  ExpiresUtc: string;
  ContentType: string;
  FromUtc: string;
  ToUtc: string;
  Spans: PlaybackSpan[];
}

export interface Recording {
  Id: string;
  CameraId: string;
  StartUtc: string;
  EndUtc: string;
  DurationMs: number;
  SizeBytes: number;
  HasMotion: boolean;
  /** True when motion detection was running while the segment was recorded. Only such segments can be deleted for having no motion. */
  MotionWatched?: boolean;
}

export interface Clip {
  Id: string;
  CameraId: string;
  CameraName: string;
  Name: string;
  StartUtc: string;
  EndUtc: string;
  DurationMs: number;
  SizeBytes: number;
  Status: ClipStatus;
  StatusMessage: string | null;
  CreatedBy: string | null;
  /** When the clip is deleted. Null when it is kept for good. */
  ExpiresUtc: string | null;
  /** Key of the public link. Null when the clip is not shared. */
  ShareToken?: string | null;
  SharedUtc?: string | null;
  CreatedUtc: string;
}

/** What a public link shows of a clip. Anyone with the link can open it, without signing in. */
export interface SharedClip {
  Name: string;
  CameraName: string;
  StartUtc: string;
  EndUtc: string;
  DurationMs: number;
  SizeBytes: number;
  Status: ClipStatus;
  ExpiresUtc: string | null;
  /** The video, relative to the server. Null until the clip is ready. */
  VideoUrl: string | null;
}

export interface ClipCreate {
  CameraId: string;
  StartUtc: string;
  EndUtc: string;
  Name?: string;
}

export interface CameraEvent {
  Id: string;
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

/** One column of a motion heatmap. */
export interface EventHeatmapBucket {
  BucketStartUtc: string;
  BucketEndUtc: string;
}

/** Motion of one camera in one bucket. */
export interface EventHeatmapCell {
  /** Motion events that started in the bucket. */
  Count: number;
  /** Seconds of motion in the bucket, also from events that started earlier. */
  MotionSeconds: number;
  /** Highest score, 0 to 1. */
  PeakScore: number;
}

/** One camera of a motion heatmap. */
export interface EventHeatmapRow {
  CameraId: string;
  CameraName: string;
  TotalCount: number;
  TotalMotionSeconds: number;
  Cells: EventHeatmapCell[];
}

/** Motion per camera and time bucket. Every camera has a row, also without motion. */
export interface EventHeatmap {
  FromUtc: string;
  ToUtc: string;
  BucketMinutes: number;
  MaxMotionSeconds: number;
  TotalCount: number;
  Buckets: EventHeatmapBucket[];
  Cameras: EventHeatmapRow[];
}

/** The window of a heatmap. The server keeps fromUtc as given, so buckets can follow local hours. */
export interface EventHeatmapQuery {
  fromUtc: Date | string;
  toUtc: Date | string;
  bucketMinutes: number;
  cameraId?: string | null;
}

/** One input of an AI connection form. */
export interface AiField {
  Name: string;
  Label: string;
  Type: AiFieldType;
  Required: boolean;
  Default: string | null;
  Options: string[];
  /** Show this field only while the named field has one of the values in ShowWhenValue. */
  ShowWhenField: string | null;
  /** One value, or several with | between them. */
  ShowWhenValue: string | null;
}

export interface AiProvider {
  Provider: string;
  Name: string;
  Kind: AiConnectionKind;
  Capabilities: string[];
  Fields: AiField[];
}

export interface AiCatalog {
  Providers: AiProvider[];
}

export interface AiConnection {
  Id: string;
  Name: string;
  Kind: AiConnectionKind;
  Provider: string;
  Model: string | null;
  Active: boolean;
  Fields: Record<string, string>;
  /** Names of the stored secrets. Their values are never returned. */
  SecretNames: string[];
  CreatedUtc: string;
  LastUpdateUtc: string;
}

export interface AiConnectionSave {
  Name: string;
  Provider: string;
  Model: string | null;
  Active: boolean;
  Fields: Record<string, string>;
  /** Left out: keep. Null: remove. Text: replace. */
  Secrets: Record<string, string | null>;
}

export interface AiTestResult {
  Success: boolean;
  Message: string | null;
  DurationMs: number;
}

/** A way to talk to a camera, such as ONVIF or Hikvision ISAPI, and what it can do on this camera. */
export interface CameraInterface {
  Name: string;
  Answered: boolean;
  NeedsSignIn: boolean;
  CanSetLabel: boolean;
  CanSetClock: boolean;
  Message: string | null;
}

/** What a camera says about itself, read now, and what Wink can change on it. */
export interface CameraDevice {
  CameraId: string;
  WebUrl: string | null;
  Manufacturer: string | null;
  Model: string | null;
  FirmwareVersion: string | null;
  SerialNumber: string | null;
  HardwareId: string | null;
  MacAddress: string | null;
  DeviceName: string | null;
  OnvifServices: string[];
  Interfaces: CameraInterface[];
  Label: string | null;
  LabelInterface: string | null;
  ClockMode: string | null;
  ClockTimeZone: string | null;
  /** Time on the camera clock, without a zone, such as 2026-12-14T09:26:29. */
  CameraTime: string | null;
  ClockInterface: string | null;
  /** Time zone of the household, from settings. */
  TimeZone: string | null;
  LocalTime: string | null;
  ClockCorrect: boolean | null;
  Message: string | null;
  ReadUtc: string;
}

/** Changes to make on the camera itself. */
export interface CameraDeviceChange {
  Label?: string | null;
  SetClock?: boolean;
}

/** What happened to the clock of one camera. */
export interface CameraClockResult {
  CameraId: string;
  CameraName: string;
  Success: boolean;
  Changed: boolean;
  CameraTime: string | null;
  Message: string | null;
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
  CamerasNew: number;
  ClipsTotal: number;
  ClipBytes: number;
  EventsLast24Hours: number;
  EventsUnacknowledged: number;
  RecordingsTotal: number;
  RecordingBytes: number | null;
  FreeBytes: number | null;
  RecordingBytesPerHour?: number | null;
  RecordingRetentionHours?: number;
  RecordingBytesNeeded?: number | null;
  RecordingBytesAvailable?: number | null;
  /**
   * Hours of video that fit in RecordingBytesAvailable, counting that video without motion is deleted sooner on some cameras.
   * Null when the rate or the free space is not known.
   */
  RecordingHoursAvailable?: number | null;
}

export interface Health {
  Status: string;
  Version: string;
  StartedUtc: string;
  UptimeSeconds: number;
  FfmpegAvailable: boolean;
}

export interface ServerInfo {
  Version: string;
  StartedUtc: string;
  UptimeSeconds: number;
  Runtime: string;
  OperatingSystem: string;
  FfmpegVersion: string | null;
  DatabaseType: string;
  SchemaVersion: number;
  RecordingEnabled: boolean;
  MotionEnabled: boolean;
  AnalysisEnabled: boolean;
  DiscoveryEnabled: boolean;
  /** Hours that recordings are kept before they are deleted. */
  RecordingRetentionHours: number;
  /** Days that clips are kept. 0 keeps them for good. */
  ClipRetentionDays: number;
  StorageDirectory: string;
  SettingsFile: string;
  LiveStreams: number;
}

/** Either an email address and password, or an access key and its secret. */
export interface SignInDetails {
  email?: string;
  password?: string;
  accessKey?: string;
  secretKey?: string;
}
