BEGIN IMMEDIATE;

CREATE TABLE "JobEmailFreshness" (
	"jobId" INTEGER NOT NULL PRIMARY KEY,
	"sentOnUtcTicks" INTEGER NOT NULL,
	FOREIGN KEY ("jobId") REFERENCES "Jobs" ("id") ON DELETE CASCADE
);

INSERT INTO "MigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261215090000_AddJobEmailFreshness', '11.0.0');

COMMIT;
