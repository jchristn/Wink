// Form layout for Settings. Ranges match the server, which clamps every value again.
export const DATABASE_TYPES = ['Sqlite', 'Mysql', 'Postgresql', 'SqlServer'];
export const OTLP_PROTOCOLS = ['grpc', 'httpprotobuf'];

export const SETTINGS_SECTIONS = [
  {
    id: 'storage',
    key: 'Recording',
    fields: [
      { path: 'Recording.RetentionHours', type: 'number', min: 1, max: 87600, span: 1 },
      { path: 'Clips.RetentionDays', type: 'number', min: 0, max: 36500, span: 24 },
      { path: 'Clips.MaxMinutes', type: 'number', min: 1, max: 720 },
      { path: 'Recording.MaxStorageGigabytes', type: 'number', min: 0, max: 1048576 },
      { path: 'Recording.MinimumFreeGigabytes', type: 'number', min: 0, max: 1048576 },
      { path: 'Media.StorageDirectory', type: 'text', required: true, wide: true }
    ]
  },
  {
    id: 'recording',
    key: 'Recording',
    fields: [
      { path: 'Recording.Enable', type: 'bool' },
      { path: 'Recording.SegmentSeconds', type: 'number', min: 5, max: 3600 },
      { path: 'Recording.MotionPaddingSeconds', type: 'number', min: 0, max: 600 }
    ]
  },
  {
    id: 'motion',
    key: 'Motion',
    fields: [
      { path: 'Motion.Enable', type: 'bool' },
      { path: 'Motion.FramesPerSecond', type: 'number', min: 1, max: 10 },
      { path: 'Motion.CooldownSeconds', type: 'number', min: 1, max: 300 }
    ]
  },
  {
    id: 'discovery',
    key: 'Discovery',
    fields: [
      { path: 'Discovery.Enable', type: 'bool' },
      { path: 'Discovery.ScanAddresses', type: 'bool' },
      { path: 'Discovery.LearnFromRequests', type: 'bool' },
      { path: 'Discovery.Subnets', type: 'networks', wide: true },
      { path: 'Discovery.IntervalSeconds', type: 'number', min: 15, max: 86400 },
      { path: 'Discovery.TimeoutMs', type: 'number', min: 500, max: 30000, unit: 'ms' }
    ]
  },
  {
    id: 'cameras',
    key: 'Cameras',
    fields: [
      { path: 'Cameras.TimeZone', type: 'timeZone' },
      { path: 'Cameras.KeepClocksSet', type: 'bool' }
    ]
  },
  {
    id: 'analysis',
    key: 'Analysis',
    fields: [
      { path: 'Analysis.Enable', type: 'bool' },
      { path: 'Analysis.ConnectionId', type: 'connection', required: true, showIf: (s) => s.Analysis.Enable },
      { path: 'Analysis.Model', type: 'nullableText' },
      { path: 'Analysis.TimeoutMs', type: 'number', min: 1000, max: 600000, unit: 'ms' },
      { path: 'Analysis.MaxOutputTokens', type: 'number', min: 16, max: 8192 },
      { path: 'Analysis.Prompt', type: 'textarea', required: true, wide: true }
    ]
  },
  {
    // Sent by servers that have alerts. The relay switch is a panel of its own in the relay group, not a field.
    id: 'notifications',
    key: 'Notifications',
    optional: true,
    fields: [
      { path: 'Notifications.Enable', type: 'bool' },
      { path: 'Notifications.IncludeCameraNames', type: 'bool' },
      { path: 'Notifications.CooldownSeconds', type: 'number', min: 0, max: 3600 },
      { path: 'Notifications.DeliveryRetentionDays', type: 'number', min: 1, max: 365, span: 24 },
      { path: 'Notifications.PublicUrl', type: 'nullableText', url: 'http', wide: true },
      { path: 'Notifications.SendTimeoutMs', type: 'number', min: 1000, max: 60000, unit: 'ms' },
      { path: 'Notifications.MaxAttempts', type: 'number', min: 1, max: 5 },
      { path: 'Notifications.SnapshotWaitSeconds', type: 'number', min: 0, max: 30 },
      { path: 'Notifications.WebhookLinkMinutes', type: 'number', min: 5, max: 1440 },
      { path: 'Notifications.Relay.Url', type: 'text', required: true, url: 'https', wide: true, group: 'relay' },
      { path: 'Notifications.Relay.AccessKey', type: 'nullableText', group: 'relay' },
      { path: 'Notifications.Relay.SecretKey', type: 'secret', nullable: true, group: 'relay' }
    ]
  },
  {
    id: 'liveView',
    key: 'LiveView',
    fields: [
      { path: 'LiveView.SegmentSeconds', type: 'number', min: 1, max: 10 },
      { path: 'LiveView.IdleTimeoutSeconds', type: 'number', min: 10, max: 600 },
      { path: 'LiveView.MaxStreams', type: 'number', min: 1, max: 256 }
    ]
  },
  {
    id: 'security',
    key: 'Security',
    fields: [
      { path: 'Security.EncryptionKey', type: 'secret' },
      { path: 'Security.SessionLifetimeMinutes', type: 'number', min: 5, max: 43200 },
      { path: 'Security.MediaLinkLifetimeMinutes', type: 'number', min: 1, max: 1440 },
      { path: 'Security.MaxFailedSignInsPerMinute', type: 'number', min: 3, max: 1000 },
      { path: 'Security.AuditRetentionDays', type: 'number', min: 1, max: 3650 }
    ]
  },
  {
    id: 'rest',
    key: 'Rest',
    fields: [
      { path: 'Rest.Hostname', type: 'text', required: true },
      { path: 'Rest.Port', type: 'number', min: 1, max: 65535 },
      { path: 'Rest.Ssl', type: 'bool' },
      { path: 'Rest.MaxRequestBodyBytes', type: 'number', min: 1024, max: 4294967296, unit: 'bytes' }
    ]
  },
  {
    id: 'database',
    key: 'Database',
    fields: [
      { path: 'Database.Type', type: 'select', options: DATABASE_TYPES },
      { path: 'Database.Filename', type: 'text', required: true, showIf: (s) => s.Database.Type === 'Sqlite' },
      { path: 'Database.Hostname', type: 'nullableText', showIf: (s) => s.Database.Type !== 'Sqlite' },
      { path: 'Database.Port', type: 'number', min: 0, max: 65535, showIf: (s) => s.Database.Type !== 'Sqlite' },
      { path: 'Database.DatabaseName', type: 'nullableText', showIf: (s) => s.Database.Type !== 'Sqlite' },
      { path: 'Database.Username', type: 'nullableText', showIf: (s) => s.Database.Type !== 'Sqlite' },
      { path: 'Database.Password', type: 'secret', nullable: true, showIf: (s) => s.Database.Type !== 'Sqlite' },
      { path: 'Database.TrustServerCertificate', type: 'bool', showIf: (s) => s.Database.Type !== 'Sqlite' },
      { path: 'Database.CommandTimeoutSeconds', type: 'number', min: 1, max: 3600 }
    ]
  },
  {
    id: 'media',
    key: 'Media',
    fields: [
      { path: 'Media.FfmpegPath', type: 'text' },
      { path: 'Media.FfprobePath', type: 'text' },
      { path: 'Media.ProbeTimeoutMs', type: 'number', min: 1000, max: 120000, unit: 'ms' }
    ]
  },
  {
    id: 'requestHistory',
    key: 'RequestHistory',
    fields: [
      { path: 'RequestHistory.Enable', type: 'bool' },
      { path: 'RequestHistory.RetentionDays', type: 'number', min: 1, max: 3650 },
      { path: 'RequestHistory.MaxRequestBodyBytes', type: 'number', min: 0, max: 1048576, unit: 'bytes' },
      { path: 'RequestHistory.MaxResponseBodyBytes', type: 'number', min: 0, max: 1048576, unit: 'bytes' }
    ]
  },
  {
    id: 'logging',
    key: 'Logging',
    fields: [
      { path: 'Logging.ConsoleLogging', type: 'bool' },
      { path: 'Logging.EnableColors', type: 'bool' },
      { path: 'Logging.LogDirectory', type: 'nullableText' },
      { path: 'Logging.LogFilename', type: 'nullableText' },
      { path: 'Logging.MinimumSeverity', type: 'select', options: [0, 1, 2, 3, 4, 5, 6, 7], optionLabel: 'severity' }
    ],
    arrays: [
      {
        path: 'Logging.Servers',
        itemFields: [
          { name: 'Hostname', type: 'text', required: true },
          { name: 'Port', type: 'number', min: 1, max: 65535 }
        ],
        newItem: () => ({ Hostname: '127.0.0.1', Port: 514 })
      }
    ]
  },
  {
    id: 'telemetry',
    key: 'Telemetry',
    fields: [
      { path: 'Telemetry.Enable', type: 'bool' },
      { path: 'Telemetry.ServiceName', type: 'text', required: true },
      { path: 'Telemetry.OtlpEnable', type: 'bool' },
      { path: 'Telemetry.OtlpEndpoint', type: 'text', required: true },
      { path: 'Telemetry.OtlpProtocol', type: 'select', options: OTLP_PROTOCOLS },
      { path: 'Telemetry.PrometheusEnable', type: 'bool' },
      { path: 'Telemetry.PrometheusHostname', type: 'text' },
      { path: 'Telemetry.PrometheusPort', type: 'number', min: 1, max: 65535 },
      { path: 'Telemetry.PrometheusPath', type: 'text' },
      { path: 'Telemetry.LokiEnable', type: 'bool' },
      { path: 'Telemetry.LokiEndpoint', type: 'text' },
      { path: 'Telemetry.ExportLogs', type: 'bool' },
      { path: 'Telemetry.MetricExportIntervalMs', type: 'number', min: 1000, max: 300000, unit: 'ms' },
      { path: 'Telemetry.TraceSamplingRatio', type: 'number', min: 0, max: 1, step: 0.05, float: true }
    ]
  }
];
