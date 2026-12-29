-- SQLite create script captured from the 0.28.9.3 model before the material split.
CREATE TABLE "ArkNovaSpecialCards" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_ArkNovaSpecialCards" PRIMARY KEY,
    "Symbol1" INTEGER NULL,
    "Symbol2" INTEGER NULL,
    "Symbol3" INTEGER NULL,
    "IsArchived" INTEGER NOT NULL,
    CONSTRAINT "CK_ArkNovaSpecialCards_Symbols" CHECK ((Symbol1 IS NULL OR Symbol1 BETWEEN 1 AND 14) AND (Symbol2 IS NULL OR Symbol2 BETWEEN 1 AND 14) AND (Symbol3 IS NULL OR Symbol3 BETWEEN 1 AND 14) AND (Symbol2 IS NULL OR Symbol1 IS NOT NULL) AND (Symbol3 IS NULL OR Symbol2 IS NOT NULL))
);

CREATE TABLE "ArkNovaUserContent" (
    "ResourceType" TEXT NOT NULL,
    "ObjectId" TEXT NOT NULL,
    "Name" TEXT NOT NULL,
    CONSTRAINT "PK_ArkNovaUserContent" PRIMARY KEY ("ResourceType", "ObjectId"),
    CONSTRAINT "CK_ArkNovaUserContent_Name" CHECK (length(trim(Name)) BETWEEN 1 AND 120),
    CONSTRAINT "CK_ArkNovaUserContent_Type" CHECK (ResourceType IN ('special-card', 'zoo-plan'))
);

CREATE TABLE "ArkNovaZooPlans" (
    "Number" INTEGER NOT NULL CONSTRAINT "PK_ArkNovaZooPlans" PRIMARY KEY
);

CREATE TABLE "Games" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_Games" PRIMARY KEY,
    "Key" TEXT NOT NULL,
    "Name" TEXT COLLATE "BGT_NAME" NOT NULL,
    "BadgeText" TEXT NOT NULL,
    "MinPlayers" INTEGER NOT NULL,
    "MaxPlayers" INTEGER NOT NULL,
    CONSTRAINT "CK_Games_BadgeText" CHECK (length(trim("BadgeText")) > 0 AND "BadgeText" = trim("BadgeText")),
    CONSTRAINT "CK_Games_Key" CHECK (length(trim("Key")) BETWEEN 1 AND 100 AND "Key" = trim("Key")),
    CONSTRAINT "CK_Games_Name" CHECK (length(trim("Name")) BETWEEN 1 AND 100 AND "Name" COLLATE BINARY = trim("Name")),
    CONSTRAINT "CK_Games_PlayerLimits" CHECK ("MinPlayers" >= 1 AND "MaxPlayers" >= "MinPlayers")
);

CREATE TABLE "Groups" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_Groups" PRIMARY KEY,
    "Name" TEXT COLLATE "BGT_NAME" NOT NULL,
    "IsArchived" INTEGER NOT NULL
);

CREATE TABLE "Players" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_Players" PRIMARY KEY,
    "Name" TEXT COLLATE "BGT_NAME" NOT NULL,
    "IsGuest" INTEGER NOT NULL,
    "IsArchived" INTEGER NOT NULL,
    "CreatedAt" TEXT NOT NULL
);

CREATE TABLE "TerraformingMarsMaterials" (
    "Kind" INTEGER NOT NULL,
    "Id" TEXT NOT NULL,
    "UserName" TEXT NULL,
    "IsArchived" INTEGER NOT NULL,
    CONSTRAINT "PK_TerraformingMarsMaterials" PRIMARY KEY ("Kind", "Id")
);

CREATE TABLE "ManualGames" (
    "GameId" TEXT NOT NULL CONSTRAINT "PK_ManualGames" PRIMARY KEY,
    "ResultMode" INTEGER NOT NULL,
    "PointsMode" INTEGER NOT NULL,
    "AllowNegativePoints" INTEGER NOT NULL,
    "AllowTies" INTEGER NOT NULL,
    "PointsResultMode" INTEGER NOT NULL,
    "CapturePlayerOrder" INTEGER NOT NULL,
    "CapturePlayerColors" INTEGER NOT NULL,
    CONSTRAINT "CK_ManualGames_Automatic" CHECK (PointsResultMode = 0 OR (PointsMode = 1 AND ResultMode IN (2, 3))),
    CONSTRAINT "CK_ManualGames_Modes" CHECK (ResultMode IN (0, 1, 2, 3) AND PointsMode IN (0, 1, 2) AND PointsResultMode IN (0, 1, 2)),
    CONSTRAINT "CK_ManualGames_NegativePoints" CHECK (NOT AllowNegativePoints OR PointsMode <> 0),
    CONSTRAINT "CK_ManualGames_Shared" CHECK (PointsMode <> 2 OR ResultMode = 1),
    CONSTRAINT "CK_ManualGames_Ties" CHECK (NOT AllowTies OR ResultMode IN (2, 3)),
    CONSTRAINT "FK_ManualGames_Games_GameId" FOREIGN KEY ("GameId") REFERENCES "Games" ("Id") ON DELETE CASCADE
);

CREATE TABLE "GameSessions" (
    "Id" TEXT NOT NULL CONSTRAINT "PK_GameSessions" PRIMARY KEY,
    "GameId" TEXT NOT NULL,
    "GroupId" TEXT NOT NULL,
    "Status" INTEGER NOT NULL,
    "StartedAt" TEXT NOT NULL,
    "EndedAt" TEXT NULL,
    "ModifiedAt" TEXT NOT NULL,
    "PausedAt" TEXT NULL,
    "AdministrationDuration" INTEGER NULL,
    "PausedDuration" INTEGER NOT NULL DEFAULT 0,
    CONSTRAINT "FK_GameSessions_Games_GameId" FOREIGN KEY ("GameId") REFERENCES "Games" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_GameSessions_Groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES "Groups" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "GroupGames" (
    "GroupId" TEXT NOT NULL,
    "GameId" TEXT NOT NULL,
    CONSTRAINT "PK_GroupGames" PRIMARY KEY ("GroupId", "GameId"),
    CONSTRAINT "FK_GroupGames_Games_GameId" FOREIGN KEY ("GameId") REFERENCES "Games" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_GroupGames_Groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES "Groups" ("Id") ON DELETE CASCADE
);

CREATE TABLE "GroupPlayers" (
    "GroupId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "DefaultOrder" INTEGER NOT NULL,
    CONSTRAINT "PK_GroupPlayers" PRIMARY KEY ("GroupId", "PlayerId"),
    CONSTRAINT "CK_GroupPlayers_DefaultOrder_Positive" CHECK (DefaultOrder > 0),
    CONSTRAINT "FK_GroupPlayers_Groups_GroupId" FOREIGN KEY ("GroupId") REFERENCES "Groups" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_GroupPlayers_Players_PlayerId" FOREIGN KEY ("PlayerId") REFERENCES "Players" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "GameSessionPlayers" (
    "GameSessionId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "Order" INTEGER NULL,
    "Placement" INTEGER NULL,
    CONSTRAINT "PK_GameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
    CONSTRAINT "CK_GameSessionPlayers_Order_Positive" CHECK ("Order" IS NULL OR "Order" > 0),
    CONSTRAINT "CK_GameSessionPlayers_Placement_Positive" CHECK (Placement IS NULL OR Placement > 0),
    CONSTRAINT "FK_GameSessionPlayers_GameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "GameSessions" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_GameSessionPlayers_Players_PlayerId" FOREIGN KEY ("PlayerId") REFERENCES "Players" ("Id") ON DELETE RESTRICT
);

CREATE TABLE "ManualGameSessions" (
    "GameSessionId" TEXT NOT NULL CONSTRAINT "PK_ManualGameSessions" PRIMARY KEY,
    "CooperativeWon" INTEGER NULL,
    "SharedPoints" INTEGER NULL,
    "ScoringRulesSnapshot_AllowNegativePoints" INTEGER NOT NULL,
    "ScoringRulesSnapshot_AllowTies" INTEGER NOT NULL,
    "ScoringRulesSnapshot_PointsMode" INTEGER NOT NULL,
    "ScoringRulesSnapshot_PointsResultMode" INTEGER NOT NULL,
    "ScoringRulesSnapshot_ResultMode" INTEGER NOT NULL,
    CONSTRAINT "FK_ManualGameSessions_GameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "GameSessions" ("Id") ON DELETE CASCADE
);

CREATE TABLE "TerraformingMarsGameSessions" (
    "GameSessionId" TEXT NOT NULL CONSTRAINT "PK_TerraformingMarsGameSessions" PRIMARY KEY,
    "PlanKind" INTEGER NOT NULL,
    "PlanId" TEXT NULL,
    "CaptureCorporations" INTEGER NULL,
    "CaptureGenerations" INTEGER NULL,
    "Drafting" INTEGER NULL,
    "Revision" INTEGER NOT NULL,
    "LockedUntil" TEXT NULL,
    CONSTRAINT "CK_PlanKind" CHECK (PlanKind = 0),
    CONSTRAINT "FK_TerraformingMarsGameSessions_GameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "GameSessions" ("Id") ON DELETE CASCADE,
    CONSTRAINT "FK_TerraformingMarsGameSessions_TerraformingMarsMaterials_PlanKind_PlanId" FOREIGN KEY ("PlanKind", "PlanId") REFERENCES "TerraformingMarsMaterials" ("Kind", "Id") ON DELETE RESTRICT
);

CREATE TABLE "GroupGamePlayerColors" (
    "GroupId" TEXT NOT NULL,
    "GameId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "DefaultColor" INTEGER NOT NULL,
    CONSTRAINT "PK_GroupGamePlayerColors" PRIMARY KEY ("GroupId", "GameId", "PlayerId"),
    CONSTRAINT "CK_GroupGamePlayerColors_Color" CHECK (DefaultColor BETWEEN 1 AND 12),
    CONSTRAINT "FK_GroupGamePlayerColors_Games_GameId" FOREIGN KEY ("GameId") REFERENCES "Games" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_GroupGamePlayerColors_GroupPlayers_GroupId_PlayerId" FOREIGN KEY ("GroupId", "PlayerId") REFERENCES "GroupPlayers" ("GroupId", "PlayerId") ON DELETE CASCADE
);

CREATE TABLE "ArkNovaGameSessionPlayers" (
    "GameSessionId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "SelectedZooPlanNumber" INTEGER NOT NULL,
    "Attractiveness" INTEGER NULL,
    "Conservation" INTEGER NULL,
    "Reputation" INTEGER NULL,
    CONSTRAINT "PK_ArkNovaGameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
    CONSTRAINT "CK_ArkNovaGameSessionPlayers_Attractiveness_Range" CHECK (Attractiveness IS NULL OR (Attractiveness >= 0 AND Attractiveness <= 113)),
    CONSTRAINT "CK_ArkNovaGameSessionPlayers_Conservation_Range" CHECK (Conservation IS NULL OR (Conservation >= 0 AND Conservation <= 41)),
    CONSTRAINT "CK_ArkNovaGameSessionPlayers_Reputation_Range" CHECK (Reputation IS NULL OR (Reputation >= 1 AND Reputation <= 15)),
    CONSTRAINT "CK_ArkNovaGameSessionPlayers_SelectedZooPlan_Range" CHECK (SelectedZooPlanNumber >= 1 AND SelectedZooPlanNumber <= 17),
    CONSTRAINT "FK_ArkNovaGameSessionPlayers_ArkNovaZooPlans_SelectedZooPlanNumber" FOREIGN KEY ("SelectedZooPlanNumber") REFERENCES "ArkNovaZooPlans" ("Number") ON DELETE RESTRICT,
    CONSTRAINT "FK_ArkNovaGameSessionPlayers_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE
);

CREATE TABLE "ArkNovaGameSessionSpecialCardAssignments" (
    "GameSessionId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "SpecialCardId" TEXT NOT NULL,
    CONSTRAINT "PK_ArkNovaGameSessionSpecialCardAssignments" PRIMARY KEY ("GameSessionId", "PlayerId", "SpecialCardId"),
    CONSTRAINT "FK_ArkNovaGameSessionSpecialCardAssignments_ArkNovaSpecialCards_SpecialCardId" FOREIGN KEY ("SpecialCardId") REFERENCES "ArkNovaSpecialCards" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_ArkNovaGameSessionSpecialCardAssignments_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE
);

CREATE TABLE "GameSessionPlayerColors" (
    "GameSessionId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "Color" INTEGER NOT NULL,
    CONSTRAINT "PK_GameSessionPlayerColors" PRIMARY KEY ("GameSessionId", "PlayerId"),
    CONSTRAINT "CK_GameSessionPlayerColors_Color" CHECK (Color BETWEEN 1 AND 12),
    CONSTRAINT "FK_GameSessionPlayerColors_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE
);

CREATE TABLE "ManualGameSessionPlayers" (
    "GameSessionId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "Points" INTEGER NULL,
    CONSTRAINT "PK_ManualGameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
    CONSTRAINT "FK_ManualGameSessionPlayers_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE,
    CONSTRAINT "FK_ManualGameSessionPlayers_ManualGameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "ManualGameSessions" ("GameSessionId") ON DELETE CASCADE
);

CREATE TABLE "TerraformingMarsGameSessionPlayers" (
    "GameSessionId" TEXT NOT NULL,
    "PlayerId" TEXT NOT NULL,
    "CorporationKind" INTEGER NOT NULL,
    "CorporationId" TEXT NULL,
    "Points" INTEGER NULL,
    CONSTRAINT "PK_TerraformingMarsGameSessionPlayers" PRIMARY KEY ("GameSessionId", "PlayerId"),
    CONSTRAINT "CK_CorporationKind" CHECK (CorporationKind = 1),
    CONSTRAINT "FK_TerraformingMarsGameSessionPlayers_GameSessionPlayers_GameSessionId_PlayerId" FOREIGN KEY ("GameSessionId", "PlayerId") REFERENCES "GameSessionPlayers" ("GameSessionId", "PlayerId") ON DELETE CASCADE,
    CONSTRAINT "FK_TerraformingMarsGameSessionPlayers_TerraformingMarsGameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "TerraformingMarsGameSessions" ("GameSessionId") ON DELETE CASCADE,
    CONSTRAINT "FK_TerraformingMarsGameSessionPlayers_TerraformingMarsMaterials_CorporationKind_CorporationId" FOREIGN KEY ("CorporationKind", "CorporationId") REFERENCES "TerraformingMarsMaterials" ("Kind", "Id") ON DELETE RESTRICT
);

CREATE TABLE "TerraformingMarsGenerations" (
    "GameSessionId" TEXT NOT NULL,
    "Number" INTEGER NOT NULL,
    "Duration" INTEGER NOT NULL,
    CONSTRAINT "PK_TerraformingMarsGenerations" PRIMARY KEY ("GameSessionId", "Number"),
    CONSTRAINT "CK_Generation" CHECK (Number > 0 AND Duration >= 0),
    CONSTRAINT "FK_TerraformingMarsGenerations_TerraformingMarsGameSessions_GameSessionId" FOREIGN KEY ("GameSessionId") REFERENCES "TerraformingMarsGameSessions" ("GameSessionId") ON DELETE CASCADE
);

CREATE INDEX "IX_ArkNovaGameSessionPlayers_SelectedZooPlanNumber" ON "ArkNovaGameSessionPlayers" ("SelectedZooPlanNumber");

CREATE INDEX "IX_ArkNovaGameSessionSpecialCardAssignments_SpecialCardId" ON "ArkNovaGameSessionSpecialCardAssignments" ("SpecialCardId");

CREATE UNIQUE INDEX "IX_Games_Key" ON "Games" ("Key");

CREATE UNIQUE INDEX "IX_Games_ManualName" ON "Games" ("Name") WHERE "Key" LIKE 'manual:%';

CREATE UNIQUE INDEX "IX_GameSessionPlayerColors_GameSessionId_Color" ON "GameSessionPlayerColors" ("GameSessionId", "Color");

CREATE UNIQUE INDEX "IX_GameSessionPlayers_GameSessionId_Order" ON "GameSessionPlayers" ("GameSessionId", "Order");

CREATE INDEX "IX_GameSessionPlayers_PlayerId" ON "GameSessionPlayers" ("PlayerId");

CREATE INDEX "IX_GameSessions_GameId" ON "GameSessions" ("GameId");

CREATE INDEX "IX_GameSessions_GroupId" ON "GameSessions" ("GroupId");

CREATE INDEX "IX_GroupGamePlayerColors_GameId" ON "GroupGamePlayerColors" ("GameId");

CREATE UNIQUE INDEX "IX_GroupGamePlayerColors_GroupId_GameId_DefaultColor" ON "GroupGamePlayerColors" ("GroupId", "GameId", "DefaultColor");

CREATE INDEX "IX_GroupGamePlayerColors_GroupId_PlayerId" ON "GroupGamePlayerColors" ("GroupId", "PlayerId");

CREATE INDEX "IX_GroupGames_GameId" ON "GroupGames" ("GameId");

CREATE UNIQUE INDEX "IX_GroupPlayers_GroupId_DefaultOrder" ON "GroupPlayers" ("GroupId", "DefaultOrder");

CREATE INDEX "IX_GroupPlayers_PlayerId" ON "GroupPlayers" ("PlayerId");

CREATE UNIQUE INDEX "IX_Groups_Name" ON "Groups" ("Name");

CREATE UNIQUE INDEX "IX_Players_Name" ON "Players" ("Name");

CREATE INDEX "IX_TerraformingMarsGameSessionPlayers_CorporationKind_CorporationId" ON "TerraformingMarsGameSessionPlayers" ("CorporationKind", "CorporationId");

CREATE INDEX "IX_TerraformingMarsGameSessions_PlanKind_PlanId" ON "TerraformingMarsGameSessions" ("PlanKind", "PlanId");
