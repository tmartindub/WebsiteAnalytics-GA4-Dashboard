-- Portable v1-compatible settings structure. Local database values are never committed.
CREATE TABLE IF NOT EXISTS app_settings (
    setting_name TEXT PRIMARY KEY,
    setting_value TEXT NOT NULL,
    setting_group TEXT NOT NULL DEFAULT 'general',
    description TEXT NOT NULL DEFAULT '',
    updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);
CREATE TABLE IF NOT EXISTS website_properties (
    property_key INTEGER PRIMARY KEY AUTOINCREMENT,
    display_name TEXT NOT NULL,
    website_address TEXT NOT NULL,
    ga4_property_id TEXT NOT NULL DEFAULT '',
    display_color INTEGER NOT NULL,
    enabled INTEGER NOT NULL DEFAULT 1,
    display_order INTEGER NOT NULL DEFAULT 0,
    updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP
);
