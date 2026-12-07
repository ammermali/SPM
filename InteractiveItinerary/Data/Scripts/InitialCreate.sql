CREATE TABLE IF NOT EXISTS "__EFMigrationsHistory" (
    "MigrationId" TEXT NOT NULL CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY,
    "ProductVersion" TEXT NOT NULL
);

BEGIN TRANSACTION;

CREATE TABLE "Itineraries" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Itineraries" PRIMARY KEY AUTOINCREMENT,
    "Title" TEXT NULL,
    "Description" TEXT NULL,
    "Theme" TEXT NULL,
    "Status" TEXT NOT NULL,
    "CreatedAt" TEXT NOT NULL,
    "UpdatedAt" TEXT NOT NULL,
    "GeographicArea" TEXT NULL
);

CREATE TABLE "Stops" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Stops" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "Description" TEXT NOT NULL,
    "Address" TEXT NOT NULL,
    "Latitude" REAL NOT NULL,
    "Longitude" REAL NOT NULL
);

CREATE TABLE "ItineraryStops" (
    "ItineraryId" INTEGER NOT NULL,
    "StopId" INTEGER NOT NULL,
    "Position" INTEGER NOT NULL,
    CONSTRAINT "PK_ItineraryStops" PRIMARY KEY ("ItineraryId", "StopId"),
    CONSTRAINT "FK_ItineraryStops_Itineraries_ItineraryId" FOREIGN KEY ("ItineraryId") REFERENCES "Itineraries" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ItineraryStops_Stops_StopId" FOREIGN KEY ("StopId") REFERENCES "Stops" ("Id") ON DELETE RESTRICT
);

CREATE INDEX "IX_Itineraries_Status" ON "Itineraries" ("Status");

CREATE INDEX "IX_ItineraryStops_ItineraryId_Position" ON "ItineraryStops" ("ItineraryId", "Position");

CREATE INDEX "IX_ItineraryStops_StopId" ON "ItineraryStops" ("StopId");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261119160016_InitialCreate', '8.0.11');

COMMIT;

BEGIN TRANSACTION;

CREATE TABLE "ef_temp_Stops" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Stops" PRIMARY KEY AUTOINCREMENT,
    "Address" TEXT NOT NULL,
    "Description" TEXT NOT NULL,
    "Latitude" REAL NOT NULL,
    "Longitude" REAL NOT NULL,
    "Name" TEXT NOT NULL,
    CONSTRAINT "CK_Stops_Address_NotEmpty" CHECK (length(trim("Address")) > 0),
    CONSTRAINT "CK_Stops_Latitude" CHECK ("Latitude" BETWEEN -90 AND 90),
    CONSTRAINT "CK_Stops_Longitude" CHECK ("Longitude" BETWEEN -180 AND 180),
    CONSTRAINT "CK_Stops_Name_NotEmpty" CHECK (length(trim("Name")) > 0)
);

INSERT INTO "ef_temp_Stops" ("Id", "Address", "Description", "Latitude", "Longitude", "Name")
SELECT "Id", "Address", "Description", "Latitude", "Longitude", "Name"
FROM "Stops";

CREATE TABLE "ef_temp_ItineraryStops" (
    "ItineraryId" INTEGER NOT NULL,
    "StopId" INTEGER NOT NULL,
    "Position" INTEGER NOT NULL,
    CONSTRAINT "PK_ItineraryStops" PRIMARY KEY ("ItineraryId", "StopId"),
    CONSTRAINT "CK_ItineraryStops_Position" CHECK ("Position" >= 0),
    CONSTRAINT "FK_ItineraryStops_Itineraries_ItineraryId" FOREIGN KEY ("ItineraryId") REFERENCES "Itineraries" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_ItineraryStops_Stops_StopId" FOREIGN KEY ("StopId") REFERENCES "Stops" ("Id") ON DELETE RESTRICT
);

INSERT INTO "ef_temp_ItineraryStops" ("ItineraryId", "StopId", "Position")
SELECT "ItineraryId", "StopId", "Position"
FROM "ItineraryStops";

CREATE TABLE "ef_temp_Itineraries" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Itineraries" PRIMARY KEY AUTOINCREMENT,
    "CreatedAt" TEXT NOT NULL,
    "Description" TEXT NULL,
    "GeographicArea" TEXT NULL,
    "Status" TEXT NOT NULL,
    "Theme" TEXT NULL,
    "Title" TEXT NULL,
    "UpdatedAt" TEXT NOT NULL,
    CONSTRAINT "CK_Itineraries_Status" CHECK ("Status" IN ('DRAFT', 'PUBLISHED')),
    CONSTRAINT "CK_Itineraries_UpdatedAt" CHECK ("UpdatedAt" >= "CreatedAt")
);

INSERT INTO "ef_temp_Itineraries" ("Id", "CreatedAt", "Description", "GeographicArea", "Status", "Theme", "Title", "UpdatedAt")
SELECT "Id", "CreatedAt", "Description", "GeographicArea", "Status", "Theme", "Title", "UpdatedAt"
FROM "Itineraries";

COMMIT;

PRAGMA foreign_keys = 0;

BEGIN TRANSACTION;

DROP TABLE "Stops";

ALTER TABLE "ef_temp_Stops" RENAME TO "Stops";

DROP TABLE "ItineraryStops";

ALTER TABLE "ef_temp_ItineraryStops" RENAME TO "ItineraryStops";

DROP TABLE "Itineraries";

ALTER TABLE "ef_temp_Itineraries" RENAME TO "Itineraries";

COMMIT;

PRAGMA foreign_keys = 1;

BEGIN TRANSACTION;

CREATE INDEX "IX_ItineraryStops_ItineraryId_Position" ON "ItineraryStops" ("ItineraryId", "Position");

CREATE INDEX "IX_ItineraryStops_StopId" ON "ItineraryStops" ("StopId");

CREATE INDEX "IX_Itineraries_Status" ON "Itineraries" ("Status");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261119160507_AddEntityConstraints', '8.0.11');

COMMIT;

BEGIN TRANSACTION;

ALTER TABLE "Itineraries" ADD "PublishedAt" TEXT NULL;

CREATE TABLE "ef_temp_Itineraries" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Itineraries" PRIMARY KEY AUTOINCREMENT,
    "CreatedAt" TEXT NOT NULL,
    "Description" TEXT NULL,
    "GeographicArea" TEXT NULL,
    "PublishedAt" TEXT NULL,
    "Status" TEXT NOT NULL,
    "Theme" TEXT NULL,
    "Title" TEXT NULL,
    "UpdatedAt" TEXT NOT NULL,
    CONSTRAINT "CK_Itineraries_PublishedAt" CHECK ("Status" <> 'PUBLISHED' OR "PublishedAt" IS NOT NULL),
    CONSTRAINT "CK_Itineraries_Status" CHECK ("Status" IN ('DRAFT', 'PUBLISHED')),
    CONSTRAINT "CK_Itineraries_UpdatedAt" CHECK ("UpdatedAt" >= "CreatedAt")
);

INSERT INTO "ef_temp_Itineraries" ("Id", "CreatedAt", "Description", "GeographicArea", "PublishedAt", "Status", "Theme", "Title", "UpdatedAt")
SELECT "Id", "CreatedAt", "Description", "GeographicArea", "PublishedAt", "Status", "Theme", "Title", "UpdatedAt"
FROM "Itineraries";

COMMIT;

PRAGMA foreign_keys = 0;

BEGIN TRANSACTION;

DROP TABLE "Itineraries";

ALTER TABLE "ef_temp_Itineraries" RENAME TO "Itineraries";

COMMIT;

PRAGMA foreign_keys = 1;

BEGIN TRANSACTION;

CREATE INDEX "IX_Itineraries_Status" ON "Itineraries" ("Status");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261202161434_AddItineraryPublishedAt', '8.0.11');

COMMIT;

BEGIN TRANSACTION;

ALTER TABLE "Itineraries" ADD "EditorId" INTEGER NOT NULL DEFAULT 0;

CREATE TABLE "Editors" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Editors" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL
);

CREATE TABLE "Segments" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Segments" PRIMARY KEY AUTOINCREMENT,
    "ItineraryId" INTEGER NOT NULL,
    "SequenceIndex" INTEGER NOT NULL,
    "FromStopId" INTEGER NOT NULL,
    "ToStopId" INTEGER NOT NULL,
    "DistanceMeters" REAL NOT NULL,
    "DurationSeconds" REAL NOT NULL,
    "Polyline" TEXT NOT NULL,
    "IsEstimatedFallback" INTEGER NOT NULL,
    CONSTRAINT "FK_Segments_Itineraries_ItineraryId" FOREIGN KEY ("ItineraryId") REFERENCES "Itineraries" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_Segments_Stops_FromStopId" FOREIGN KEY ("FromStopId") REFERENCES "Stops" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Segments_Stops_ToStopId" FOREIGN KEY ("ToStopId") REFERENCES "Stops" ("Id") ON DELETE RESTRICT
);

INSERT INTO "Editors" ("Id", "Name")
VALUES (1, 'Default Editor');
SELECT changes();


CREATE INDEX "IX_Itineraries_EditorId" ON "Itineraries" ("EditorId");

CREATE INDEX "IX_Segments_FromStopId" ON "Segments" ("FromStopId");

CREATE INDEX "IX_Segments_ItineraryId_SequenceIndex" ON "Segments" ("ItineraryId", "SequenceIndex");

CREATE INDEX "IX_Segments_ToStopId" ON "Segments" ("ToStopId");

CREATE TABLE "ef_temp_Itineraries" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Itineraries" PRIMARY KEY AUTOINCREMENT,
    "CreatedAt" TEXT NOT NULL,
    "Description" TEXT NULL,
    "EditorId" INTEGER NOT NULL,
    "GeographicArea" TEXT NULL,
    "PublishedAt" TEXT NULL,
    "Status" TEXT NOT NULL,
    "Theme" TEXT NULL,
    "Title" TEXT NULL,
    "UpdatedAt" TEXT NOT NULL,
    CONSTRAINT "CK_Itineraries_PublishedAt" CHECK ("Status" <> 'PUBLISHED' OR "PublishedAt" IS NOT NULL),
    CONSTRAINT "CK_Itineraries_Status" CHECK ("Status" IN ('DRAFT', 'PUBLISHED')),
    CONSTRAINT "CK_Itineraries_UpdatedAt" CHECK ("UpdatedAt" >= "CreatedAt"),
    CONSTRAINT "FK_Itineraries_Editors_EditorId" FOREIGN KEY ("EditorId") REFERENCES "Editors" ("Id") ON DELETE RESTRICT
);

INSERT INTO "ef_temp_Itineraries" ("Id", "CreatedAt", "Description", "EditorId", "GeographicArea", "PublishedAt", "Status", "Theme", "Title", "UpdatedAt")
SELECT "Id", "CreatedAt", "Description", "EditorId", "GeographicArea", "PublishedAt", "Status", "Theme", "Title", "UpdatedAt"
FROM "Itineraries";

COMMIT;

PRAGMA foreign_keys = 0;

BEGIN TRANSACTION;

DROP TABLE "Itineraries";

ALTER TABLE "ef_temp_Itineraries" RENAME TO "Itineraries";

COMMIT;

PRAGMA foreign_keys = 1;

BEGIN TRANSACTION;

CREATE INDEX "IX_Itineraries_EditorId" ON "Itineraries" ("EditorId");

CREATE INDEX "IX_Itineraries_Status" ON "Itineraries" ("Status");

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261207153618_AddEditorAndSegments', '8.0.11');

COMMIT;

