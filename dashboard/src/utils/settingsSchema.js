// Form layout for Settings. Ranges match the server, which clamps every value again.
export const PROVIDERS = ['Ollama', 'OpenAi', 'OpenAiCompatible', 'AzureOpenAi', 'Anthropic', 'Gemini'];
export const DATABASE_TYPES = ['Sqlite', 'Mysql', 'Postgresql', 'SqlServer'];
export const OTLP_PROTOCOLS = ['grpc', 'httpprotobuf'];

export const SETTINGS_SECTIONS = [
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
    id: 'media',
    key: 'Media',
    fields: [
      { path: 'Media.StorageDirectory', type: 'text', required: true },
      { path: 'Media.FfmpegPath', type: 'text' },
      { path: 'Media.FfprobePath', type: 'text' },
      { path: 'Media.ProbeTimeoutMs', type: 'number', min: 1000, max: 120000, unit: 'ms' }
    ]
  },
  {
    id: 'recording',
    key: 'Recording',
    fields: [
      { path: 'Recording.Enable', type: 'bool' },
      { path: 'Recording.SegmentSeconds', type: 'number', min: 5, max: 3600 },
      { path: 'Recording.MotionPaddingSeconds', type: 'number', min: 0, max: 600 },
      { path: 'Recording.MaxStorageGigabytes', type: 'number', min: 0, max: 1048576 },
      { path: 'Recording.MinimumFreeGigabytes', type: 'number', min: 0, max: 1048576 }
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
    id: 'liveView',
    key: 'LiveView',
    fields: [
      { path: 'LiveView.SegmentSeconds', type: 'number', min: 1, max: 10 },
      { path: 'LiveView.IdleTimeoutSeconds', type: 'number', min: 10, max: 600 },
      { path: 'LiveView.MaxStreams', type: 'number', min: 1, max: 256 }
    ]
  },
  {
    id: 'discovery',
    key: 'Discovery',
    fields: [
      { path: 'Discovery.Enable', type: 'bool' },
      { path: 'Discovery.TimeoutMs', type: 'number', min: 500, max: 30000, unit: 'ms' }
    ]
  },
  {
    id: 'analysis',
    key: 'Analysis',
    fields: [
      { path: 'Analysis.Enable', type: 'bool' },
      { path: 'Analysis.Provider', type: 'select', options: PROVIDERS },
      { path: 'Analysis.Endpoint', type: 'nullableText' },
      { path: 'Analysis.ApiKey', type: 'secret', nullable: true },
      { path: 'Analysis.Model', type: 'text', required: true },
      { path: 'Analysis.TimeoutMs', type: 'number', min: 1000, max: 600000, unit: 'ms' },
      { path: 'Analysis.MaxOutputTokens', type: 'number', min: 16, max: 8192 },
      { path: 'Analysis.Prompt', type: 'textarea', required: true, wide: true }
    ]
  },
  {
    id: 'security',
    key: 'Security',
    fields: [
      { path: 'Security.EncryptionKey', type: 'secret' },
      { path: 'Security.AdminApiKey', type: 'secret', nullable: true },
      { path: 'Security.SessionLifetimeMinutes', type: 'number', min: 5, max: 43200 },
      { path: 'Security.MediaLinkLifetimeMinutes', type: 'number', min: 1, max: 1440 },
      { path: 'Security.MaxFailedSignInsPerMinute', type: 'number', min: 3, max: 1000 },
      { path: 'Security.AuditRetentionDays', type: 'number', min: 1, max: 3650 }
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

/** Sections the loaded settings actually contain (optional sections appear only when the server sends them). */
export function presentSections(settings) {
  return SETTINGS_SECTIONS.filter((s) => !s.optional || (settings && settings[s.key] !== undefined));
}

export function getPath(obj, path) {
  return path.split('.').reduce((o, k) => (o === null || o === undefined ? undefined : o[k]), obj);
}

export function setPath(obj, path, value) {
  const parts = path.split('.');
  const copy = Array.isArray(obj) ? obj.slice() : { ...obj };
  let cursor = copy;
  for (let i = 0; i < parts.length - 1; i += 1) {
    const k = parts[i];
    cursor[k] = Array.isArray(cursor[k]) ? cursor[k].slice() : { ...(cursor[k] || {}) };
    cursor = cursor[k];
  }
  cursor[parts[parts.length - 1]] = value;
  return copy;
}

export function isMasked(value) {
  return typeof value === 'string' && value.startsWith('****');
}

/** Client-side checks that mirror the server's guard clauses. Returns { path: messageKey }. */
export function validateSettings(settings) {
  const errors = {};
  const need = (path, value) => {
    if (value === null || value === undefined || String(value).trim() === '') errors[path] = 'settings.errors.required';
  };
  for (const section of presentSections(settings)) {
    for (const f of section.fields) {
      if (f.showIf && !f.showIf(settings)) continue;
      const v = getPath(settings, f.path);
      if (f.required) need(f.path, v);
      if (f.type === 'number' && (v === '' || v === null || !Number.isFinite(Number(v)))) errors[f.path] = 'settings.errors.number';
    }
    for (const arr of section.arrays || []) {
      const items = getPath(settings, arr.path) || [];
      const names = new Set();
      items.forEach((item, i) => {
        for (const f of arr.itemFields) {
          const p = arr.path + '.' + i + '.' + f.name;
          if (f.required) need(p, item[f.name]);
          if (f.type === 'number' && !Number.isFinite(Number(item[f.name]))) errors[p] = 'settings.errors.number';
        }
        if (item.Name) {
          const lower = String(item.Name).toLowerCase();
          if (names.has(lower)) errors[arr.path + '.' + i + '.Name'] = 'settings.errors.duplicateName';
          names.add(lower);
        }
      });
    }
  }
  return errors;
}

/** Coerce numeric strings back to numbers and clamp to the declared range before sending. */
export function normalizeForSave(settings) {
  let out = settings;
  const clamp = (f, v) => {
    if (v === '' || v === null || v === undefined) return f.type === 'nullableNumber' ? null : v;
    let n = Number(v);
    if (!Number.isFinite(n)) return v;
    if (f.min !== undefined) n = Math.max(f.min, n);
    if (f.max !== undefined) n = Math.min(f.max, n);
    return f.float || f.step ? n : Math.trunc(n);
  };
  for (const section of presentSections(settings)) {
    for (const f of section.fields) {
      if (f.showIf && !f.showIf(settings)) continue;
      if (f.type === 'number' || f.type === 'nullableNumber') out = setPath(out, f.path, clamp(f, getPath(out, f.path)));
      if (f.type === 'select' && typeof f.options[0] === 'number') out = setPath(out, f.path, Number(getPath(out, f.path)));
      if (f.type === 'nullableText' || (f.type === 'secret' && f.nullable)) {
        const v = getPath(out, f.path);
        if (v === '') out = setPath(out, f.path, null);
      }
    }
    for (const arr of section.arrays || []) {
      const items = (getPath(out, arr.path) || []).map((item) => {
        const copy = { ...item };
        for (const f of arr.itemFields) {
          if (f.type === 'number' || f.type === 'nullableNumber') copy[f.name] = clamp(f, copy[f.name]);
          if ((f.type === 'nullableText' || (f.type === 'secret' && f.nullable)) && copy[f.name] === '') copy[f.name] = null;
        }
        return copy;
      });
      out = setPath(out, arr.path, items);
    }
  }
  return out;
}
