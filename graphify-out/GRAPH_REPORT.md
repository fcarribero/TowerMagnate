# Graph Report - .  (2026-11-12)

## Corpus Check
- Large corpus: 661 files · ~323,105 words. Semantic extraction will be expensive (many Claude tokens). Consider running on a subfolder.

## Summary
- 4681 nodes · 16201 edges · 138 communities (135 shown, 3 thin omitted)
- Extraction: 99% EXTRACTED · 1% INFERRED · 0% AMBIGUOUS · INFERRED: 243 edges (avg confidence: 0.66)
- Token cost: 0 input · 0 output

## Community Hubs (Navigation)
- Perf Benchmarks
- Client Store & Demo
- Hotel Guest Trips
- Condos
- Transport Graph Tests
- Build Transport Tests
- Command API
- UI Kit Demo
- Keyboard Input
- Money & Finances
- Resident Routines
- Overlay Rendering
- Auth API
- Housekeeping Maids
- Server Gateway
- Calendar & Time
- Inspect Tests
- Shaft Building
- Customers
- Real-time Loop
- Fake Socket Testing
- Trek & Riders
- Floor & Lobby Building
- Office Routine
- Window Focus UI
- Preview Tool
- Unit Window UI
- Hotel System
- Sim State & Step
- Client Events & Snapshot
- Elevator Layer
- Structure Layer
- Elevator Draft
- Avisos Window
- Toolbar
- Santa Events
- Tower Content
- Server App & Saves
- Connection Registry
- Memory Store
- Community 40
- Community 41
- Community 42
- Community 43
- Community 44
- Community 45
- Community 46
- Community 47
- Community 48
- Community 49
- Community 50
- Community 51
- Community 52
- Community 53
- Community 54
- Community 55
- Community 56
- Community 57
- Community 58
- Community 59
- Community 60
- Community 61
- Community 62
- Community 63
- Community 64
- Community 65
- Community 66
- Community 67
- Community 68
- Community 69
- Community 70
- Community 71
- Community 72
- Community 73
- Community 74
- Community 75
- Community 76
- Community 77
- Community 78
- Community 79
- Community 80
- Community 81
- Community 82
- Community 83
- Community 84
- Community 85
- Community 86
- Community 87
- Community 88
- Community 89
- Community 90
- Community 91
- Community 92
- Community 93
- Community 94
- Community 95
- Community 96
- Community 97
- Community 98
- Community 99
- Community 100
- Community 101
- Community 102
- Community 103
- Community 104
- Community 105
- Community 106
- Community 107
- Community 108
- Community 109
- Community 110
- Community 111
- Community 112
- Community 113
- Community 114
- Community 115
- Community 116
- Community 117
- Community 118
- Community 119
- Community 120
- Community 121
- Community 122
- Community 123
- Community 124
- Community 125
- Community 126
- Community 127
- Community 128
- Community 129
- Community 130
- Community 131
- Community 132
- Community 133
- Community 134
- Community 135

## God Nodes (most connected - your core abstractions)
1. `TowerState` - 202 edges
2. `Level` - 146 edges
3. `buildTower()` - 132 edges
4. `t()` - 113 edges
5. `plainTowerPlan()` - 99 edges
6. `createTower()` - 85 edges
7. `isRecord()` - 82 edges
8. `createEngine()` - 60 edges
9. `UnitType` - 57 edges
10. `UNIT_CATALOG` - 55 edges

## Surprising Connections (you probably didn't know these)
- `TowerSnapshot` --references--> `TowerState`  [EXTRACTED]
  apps/server/src/snapshots.ts → packages/shared/src/engine.ts
- `DeltaResult` --references--> `Delta`  [EXTRACTED]
  apps/server/src/tower-socket/delta.ts → packages/shared/src/protocol/views.ts
- `diffSnapshots()` --indirect_call--> `packCar()`  [INFERRED]
  apps/server/src/tower-socket/delta.ts → packages/shared/src/protocol/packed.ts
- `diffSnapshots()` --indirect_call--> `packPerson()`  [INFERRED]
  apps/server/src/tower-socket/delta.ts → packages/shared/src/protocol/packed.ts
- `digOnce()` --indirect_call--> `command()`  [INFERRED]
  packages/engine/src/events/treasure.test.ts → apps/server/src/tower-socket/disconnected-units.test.ts

## Import Cycles
- 3-file cycle: `packages/engine/src/commands/build-lobby.ts -> packages/engine/src/step.ts -> packages/engine/src/trip-ledger.ts -> packages/engine/src/commands/build-lobby.ts`
- 3-file cycle: `packages/engine/src/office-routine.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/office-routine.ts`
- 3-file cycle: `packages/engine/src/people.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/people.ts`
- 3-file cycle: `packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/scheduler.ts`
- 3-file cycle: `packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/trip-ledger.ts -> packages/engine/src/scheduler.ts`
- 3-file cycle: `packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/upkeep.ts -> packages/engine/src/scheduler.ts`
- 3-file cycle: `packages/engine/src/money.ts -> packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/money.ts`
- 3-file cycle: `packages/engine/src/people.ts -> packages/engine/src/step.ts -> packages/engine/src/step-copy.ts -> packages/engine/src/people.ts`
- 3-file cycle: `packages/engine/src/people.ts -> packages/engine/src/step.ts -> packages/engine/src/state.ts -> packages/engine/src/people.ts`
- 3-file cycle: `packages/engine/src/leases.ts -> packages/engine/src/step.ts -> packages/engine/src/venues.ts -> packages/engine/src/leases.ts`
- 3-file cycle: `packages/engine/src/people.ts -> packages/engine/src/step.ts -> packages/engine/src/trek.ts -> packages/engine/src/people.ts`
- 3-file cycle: `packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/venues.ts -> packages/engine/src/scheduler.ts`
- 4-file cycle: `packages/engine/src/commands/build-lobby.ts -> packages/engine/src/step.ts -> packages/engine/src/trek.ts -> packages/engine/src/trip-ledger.ts -> packages/engine/src/commands/build-lobby.ts`
- 4-file cycle: `packages/engine/src/commands/build-lobby.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/trip-ledger.ts -> packages/engine/src/commands/build-lobby.ts`
- 4-file cycle: `packages/engine/src/office-routine.ts -> packages/engine/src/people.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/office-routine.ts`
- 4-file cycle: `packages/engine/src/office-routine.ts -> packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/office-routine.ts`
- 4-file cycle: `packages/engine/src/events/vip.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/population.ts -> packages/engine/src/events/vip.ts`
- 4-file cycle: `packages/engine/src/people.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/trek.ts -> packages/engine/src/people.ts`
- 4-file cycle: `packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/wedding.ts -> packages/engine/src/trip-ledger.ts -> packages/engine/src/scheduler.ts`
- 4-file cycle: `packages/engine/src/scheduler.ts -> packages/engine/src/step.ts -> packages/engine/src/trek.ts -> packages/engine/src/trip-ledger.ts -> packages/engine/src/scheduler.ts`

## Communities (138 total, 3 thin omitted)

### Community 0 - "Perf Benchmarks"
Cohesion: 0.04
Nodes (87): CASES, median(), msPerCall(), towerWithPeople(), WIDE_VIEW, PendingCommand, tower(), towerWithOffices() (+79 more)

### Community 1 - "Client Store & Demo"
Cohesion: 0.05
Nodes (59): applyDelta(), DEMO_SNAPSHOT, DemoStatusPanel(), ClientStore, ClientStoreOptions, isPlainObject(), Listener, ResyncReason (+51 more)

### Community 2 - "Hotel Guest Trips"
Cohesion: 0.06
Nodes (89): Arrival, isVipBooking(), decodeGuestRoutine(), encodeGuestRoutine(), GuestPhase, guestRoutineAt(), GuestSlots, guestsOfRoom() (+81 more)

### Community 3 - "Condos"
Cohesion: 0.05
Nodes (75): buyBackCondo(), Condo, condosDueAt(), createCondoSystem(), evaluateOwners(), isCondo(), sellCondo(), condoRun() (+67 more)

### Community 4 - "Transport Graph Tests"
Cohesion: 0.06
Nodes (68): towerCommandHandlers, Setup, ShaftStops, setStops(), engineWithoutEvents, createEngine(), towerSystems, customerStepMillis() (+60 more)

### Community 5 - "Build Transport Tests"
Cohesion: 0.05
Nodes (71): towerWithOffice(), rejection(), run(), stackedTower(), towerWith(), transport(), wideTower(), fullSiteTower() (+63 more)

### Community 6 - "Command API"
Cohesion: 0.06
Nodes (59): command(), CommandApi, CommandApiOptions, CommandOutcome, createCommandApi(), FLOOR, result(), Cell (+51 more)

### Community 7 - "UI Kit Demo"
Cohesion: 0.05
Nodes (51): DEMO_WINDOWS, DemoDialogs(), DemoWindows(), DIALOGS, FLOORS, KitDemo(), Launcher(), LobbyHeight (+43 more)

### Community 8 - "Keyboard Input"
Cohesion: 0.07
Nodes (45): isContentEditable(), isShortcutBlocked(), isSpaceHeld(), isTextEntryTarget(), NON_TEXT_INPUT_TYPES, trackSpaceKey(), sameRange(), ViewportReporter (+37 more)

### Community 9 - "Money & Finances"
Cohesion: 0.05
Nodes (62): saved(), towerWithFinances(), assertWholeDollars(), chargeMoney(), constructionFundsError(), creditMoney(), emptyWeekTotals(), ledgerWeekRollHook (+54 more)

### Community 10 - "Resident Routines"
Cohesion: 0.07
Nodes (69): isGuestAtVenue(), officeDinersAt(), Place, RoutePlanner, advance(), arriveAt(), arriveAtVenue(), attraction() (+61 more)

### Community 11 - "Overlay Rendering"
Cohesion: 0.07
Nodes (48): checkerTexture(), textures, appliesTo(), EVALUATION_COLORS, HOTEL_COLORS, HOTEL_ROOMS, isHotelRoom(), OVERLAY_HEX (+40 more)

### Community 12 - "Auth API"
Cohesion: 0.05
Nodes (44): StoredUser, AUTH_PATHS, AuthApi, AuthFailure, AuthResult, createAuthApi(), failureFor(), Fetch (+36 more)

### Community 13 - "Housekeeping Maids"
Cohesion: 0.06
Nodes (63): advanceCleaning(), advanceMaid(), advanceToRoom(), ask(), bringMaids(), claimedRooms(), createMaidSystem(), decodeMaidTask() (+55 more)

### Community 14 - "Server Gateway"
Cohesion: 0.08
Nodes (36): TowerConnectionEvents, Gateway, GatewayLogger, GatewayRuntimeOptions, ALICE_TOWER, BOB_TOWER, flush(), HELLO (+28 more)

### Community 15 - "Calendar & Time"
Cohesion: 0.05
Nodes (53): assertDate(), assertStep(), assertTime(), CalendarDateTime, civilDateOfDay(), dateOfStep(), dayOfCivilDate(), DAYS_BEFORE_MONTH (+45 more)

### Community 16 - "Inspect Tests"
Cohesion: 0.07
Nodes (25): addOfficeWorkers(), carAt(), throughTheWire(), towerWith(), towerWithShaft(), delta(), events(), createGameConnection() (+17 more)

### Community 17 - "Shaft Building"
Cohesion: 0.09
Nodes (55): shaftView(), buildShaft(), clampLevel(), isLevelPair(), nearestStop(), occupy(), resizedStops(), resizeShaft() (+47 more)

### Community 18 - "Customers"
Cohesion: 0.07
Nodes (59): advanceCustomer(), arriveAtVenue(), closingStep(), createCustomers(), CUSTOMER_VENUE_TYPES, CustomerVenue, customerVenueOf(), drawAppearanceSteps() (+51 more)

### Community 19 - "Real-time Loop"
Cohesion: 0.08
Nodes (22): FastifyInstance, loadRun(), followConnections(), stepsForElapsed(), AdvanceTower, advanceWithEngine(), MemoryStore, passTime() (+14 more)

### Community 20 - "Fake Socket Testing"
Cohesion: 0.07
Nodes (21): sendMessage(), FakeSocket, DeltaBroadcaster, DeltaBroadcasterOptions, SentState, Message, VIEW, DisconnectedUnitsCache (+13 more)

### Community 21 - "Trek & Riders"
Cohesion: 0.07
Nodes (56): spendBudget(), alightRider(), arrive(), boardRider(), checkpointsOf(), entityNumber(), entityOf(), finishFlight() (+48 more)

### Community 22 - "Floor & Lobby Building"
Cohesion: 0.11
Nodes (51): buildFloor(), newFloorColumns(), buildLobby(), heightOnLevel(), isLobbyHeight(), isLobbyLevel(), isMainLobbyLevel(), LOBBY_HEIGHTS (+43 more)

### Community 23 - "Office Routine"
Cohesion: 0.10
Nodes (55): advance(), arriveAtFastFood(), arriveAtMedicalCenter(), atOfficeDue(), beginTravel(), centersWithRoom(), changeDiners(), changeReservations() (+47 more)

### Community 24 - "Window Focus UI"
Cohesion: 0.08
Nodes (39): FOCUSABLE, focusableElements(), trapTabKey(), Drag, focusInitialElement(), frameSize(), keepFocusInside(), frameOf() (+31 more)

### Community 25 - "Preview Tool"
Cohesion: 0.08
Nodes (31): pageTitle(), bindShafts(), placeholderTowerContent(), PreviewTool, bindPreview(), PreviewStage, previewToolOf(), worldOf() (+23 more)

### Community 26 - "Unit Window UI"
Cohesion: 0.10
Nodes (46): ConfirmDialog(), t(), FilmButton(), FilmButtonProps, RowProps, TowerFacts, UnitWindow(), UnitWindowProps (+38 more)

### Community 27 - "Hotel System"
Cohesion: 0.08
Nodes (40): bookingChance(), checkIn(), CheckInResult, checkOut(), createHotelSystem(), drawStayNights(), finishCleaning(), isCheckInTime() (+32 more)

### Community 28 - "Sim State & Step"
Cohesion: 0.06
Nodes (35): maidArrivalHook, maidLeaveHook, clonePersonPool(), cloneState(), AnyCommandHandler, CommandContext, CommandHandlers, commandTypeOf() (+27 more)

### Community 29 - "Client Events & Snapshot"
Cohesion: 0.07
Nodes (42): toClientEvents(), snapshotOf(), inspectShaft(), noticeParamTexts(), buildSnapshot(), carViews(), evaluationOverlay(), facingOf() (+34 more)

### Community 30 - "Elevator Layer"
Cohesion: 0.08
Nodes (28): DrawnPerson, DrawnRider, DrawnShaftCar, ElevatorLayer, groupRiders(), NO_RIDERS, rider, shaft (+20 more)

### Community 31 - "Structure Layer"
Cohesion: 0.09
Nodes (29): StructureLayer, builtRuns(), drawnRow(), floorSubject(), isBuilt(), levelsAffectedBy(), LobbyHeight, lobbyRun() (+21 more)

### Community 32 - "Elevator Draft"
Cohesion: 0.10
Nodes (43): canAddCar(), canRemoveCar(), hasChanges(), homesOnStops(), isExpressStop(), levelsBetween(), offeredLevels(), ShaftSettings (+35 more)

### Community 33 - "Avisos Window"
Cohesion: 0.09
Nodes (23): AvisosWindow(), AvisosWindowProps, LiveAvisos(), NewsLine(), NewsLineProps, notice(), noticesInOneDelta(), Ticker() (+15 more)

### Community 34 - "Toolbar"
Cohesion: 0.10
Nodes (39): StarsValues, StatusValues, hasString(), LobbyHeightPicker(), LobbyHeightPickerProps, HarnessProps, Toolbar(), ToolbarProps (+31 more)

### Community 35 - "Santa Events"
Cohesion: 0.09
Nodes (38): forceVipVisit(), createEventsPhase(), runActiveEvents(), announceSanta(), isSantaStep(), runSanta(), buildEventViews(), viewOf() (+30 more)

### Community 36 - "Tower Content"
Cohesion: 0.09
Nodes (29): ContentDelta, ContentSnapshot, ContentUnit, Listener, office, TowerContent, TowerContentStore, structureRow() (+21 more)

### Community 37 - "Server App & Saves"
Cohesion: 0.09
Nodes (26): main(), measureSaves(), percentile(), serverDirectory, { version: serverVersion }, createSnapshotRepository(), loadLatestSnapshot(), saveSnapshot() (+18 more)

### Community 38 - "Connection Registry"
Cohesion: 0.08
Nodes (16): ConnectionRegistry, Heartbeat, FastifyInstance, GatewaySocket, inspectUnit(), AddResult, Inspections, InspectionsOptions (+8 more)

### Community 39 - "Memory Store"
Cohesion: 0.08
Nodes (21): MemoryStore, RunningTower, OneTowerStore, OneTowerStore, OneTowerStore, OfficeTower, Worker, CondoTower (+13 more)

### Community 40 - "Community 40"
Cohesion: 0.07
Nodes (37): PriceOption, PRICED_TYPES, setPrice(), PricedType, OutsideCustomerFactors, DayOfCustomers, UnitEvaluationInput, GuestRoutine (+29 more)

### Community 41 - "Community 41"
Cohesion: 0.08
Nodes (36): isWeekendDay(), Weekday, CustomerSystems, HotelGuestSystems, OfficeRoutineSystems, ProspectDemand, ResidentRoutineSystems, Recorder (+28 more)

### Community 42 - "Community 42"
Cohesion: 0.09
Nodes (28): atlasUrl(), LoadedSheet, loadSprites(), SheetLoader, atlasesDir, AtlasJson, atlasNameFromUrl(), committedFrameIds() (+20 more)

### Community 43 - "Community 43"
Cohesion: 0.11
Nodes (38): buildSecurity(), threeOffices(), placePeople(), busyTower(), runBoth(), towerWithPeople(), addHolders(), basementTower() (+30 more)

### Community 44 - "Community 44"
Cohesion: 0.10
Nodes (36): base, CENTERS_PER_FLOOR, flagEveryone(), logSystem(), OFFICES_PER_FLOOR, playtest(), playtestEngine(), PlaytestLog (+28 more)

### Community 45 - "Community 45"
Cohesion: 0.08
Nodes (30): readNewsSent(), readTreasureLevels(), addHotelBookings(), addMedicalDay(), addVenueDayCounts(), assertCurrentShape(), copyBand(), copyEntry() (+22 more)

### Community 46 - "Community 46"
Cohesion: 0.11
Nodes (34): FINANCE_ICON, FOLLOWED_ICON, MAP_ICON, NOTICES_ICON, outlineOf(), PixelIcon(), PixelIconProps, PixelPattern (+26 more)

### Community 47 - "Community 47"
Cohesion: 0.10
Nodes (27): calibrateCpu(), calibrationData(), calibrationPass(), CalibrationRecord, normalizeLag(), slowdownFactor(), agreeWithin(), combineRuns() (+19 more)

### Community 48 - "Community 48"
Cohesion: 0.11
Nodes (27): useStoreSelect(), Amount(), categoryLabel(), FinanceWindow(), FinanceWindowProps, selectFinance(), Opened(), DecisionDialogs() (+19 more)

### Community 49 - "Community 49"
Cohesion: 0.14
Nodes (38): bandAt(), boardPeople(), byShaftNumber(), chooseTarget(), closeDoors(), createElevatorSystem(), decide(), dense() (+30 more)

### Community 50 - "Community 50"
Cohesion: 0.11
Nodes (24): towerWithMainLobby(), ONE_OF_EACH, towerWithMainLobby(), planRuins(), addOccupant(), assertSpan(), byStartColumn(), clearRuinsAt() (+16 more)

### Community 51 - "Community 51"
Cohesion: 0.13
Nodes (18): cellAtCanvasPoint(), Area, areaOf(), GhostLayer, outline(), levelAtCanvasY(), RulerMark, rulerMarks() (+10 more)

### Community 52 - "Community 52"
Cohesion: 0.13
Nodes (26): BuiltCells, checkPlacement(), coveredLevels(), covers(), footprintFloors(), footprintLevels(), footprintWidth(), isGhostTool() (+18 more)

### Community 53 - "Community 53"
Cohesion: 0.12
Nodes (26): DebugRefusal, fastForward(), forceEvent(), forceSanta(), loadScenario(), SCENARIO_TOWERS, setClock(), setMoney() (+18 more)

### Community 54 - "Community 54"
Cohesion: 0.11
Nodes (18): Alarm, ALARM_END_NOTICES, ALARM_KINDS, ALARM_NOTICE_TRIGGERS, ALARM_START_NOTICES, ALARM_TRIGGERS, carKey(), COMMAND_TRIGGERS (+10 more)

### Community 55 - "Community 55"
Cohesion: 0.11
Nodes (25): GameConnection, ShaftData, band, Open(), Props, schedule, ElevatorWindows(), ElevatorWindowsProps (+17 more)

### Community 56 - "Community 56"
Cohesion: 0.11
Nodes (14): LevelRange, CulledRows, Showable, BenchCase, CASES, frameMsOf(), timeUntilRunsAgree(), PeopleLayer (+6 more)

### Community 57 - "Community 57"
Cohesion: 0.12
Nodes (22): OverlayColor, OverlayId, OverlayLegend(), LegendEntry, legendOf(), LEGENDS, OVERLAY_IDS, overlayForKey() (+14 more)

### Community 58 - "Community 58"
Cohesion: 0.06
Nodes (31): AmountsByReasonSchema, CarIndexSchema, CarLoadSchema, CarRefSchema, CarViewSchema, ColumnPositionSchema, DenseLevelPositionSchema, DisplayNameSchema (+23 more)

### Community 59 - "Community 59"
Cohesion: 0.12
Nodes (10): CommandChannel, CommandClient, MessageSender, notSent(), reject(), Toast, Toasts(), ToastsProps (+2 more)

### Community 60 - "Community 60"
Cohesion: 0.08
Nodes (29): buildCommands, CommandResultSchema, CommandSchema, demolishCommands, DemolishTarget, DemolishTargetSchema, ElevatorBand, ElevatorBandSchema (+21 more)

### Community 61 - "Community 61"
Cohesion: 0.12
Nodes (9): setup(), SfxEffect, SfxPlayer, alarm(), duckingSetup(), manifest, setup(), renderWithPlayer() (+1 more)

### Community 62 - "Community 62"
Cohesion: 0.13
Nodes (19): carKey(), carsSnap(), drawCars(), DrawnCar, drawnFrame, drawPeople(), drawRider(), drawWalker() (+11 more)

### Community 63 - "Community 63"
Cohesion: 0.09
Nodes (28): WalkableRun, blocksWalking(), subtract(), walkableLevelOfUnit(), walkableRuns(), CAR_PHASES, CarDirection, CarPhase (+20 more)

### Community 64 - "Community 64"
Cohesion: 0.15
Nodes (21): chooseSfxFormat(), sfxBaseUrl(), sfxManifestUrl(), unlockOnFirstGesture(), browserSettingsStore(), clampVolume(), DEFAULT_SOUND_SETTINGS, loadSoundSettings() (+13 more)

### Community 65 - "Community 65"
Cohesion: 0.13
Nodes (16): allLevels, towerWithShafts(), build(), demolishFloor(), towerReadyToBuild(), towerWithEmptyBasement(), withNewFloor(), withSkyLobby() (+8 more)

### Community 66 - "Community 66"
Cohesion: 0.13
Nodes (21): noDamage(), climbColumn(), climbFire(), finish(), fireCandidates(), hasBurnedOut(), ignitedAt(), igniteLevel() (+13 more)

### Community 67 - "Community 67"
Cohesion: 0.11
Nodes (26): columnsOf(), costOf(), CounterCode, Counters, DestinationTable, FirstLeg, firstLegRank(), FirstOption (+18 more)

### Community 68 - "Community 68"
Cohesion: 0.11
Nodes (10): createSession(), connectTo(), TestSocketClient, createPlayer(), createTowerRow(), insertReturningId(), TestPlayer, connect() (+2 more)

### Community 69 - "Community 69"
Cohesion: 0.10
Nodes (16): manifest, isRecord(), parseEffect(), parseSfxManifest(), SFX_FORMATS, effect, buildFloor, eventsDelta() (+8 more)

### Community 70 - "Community 70"
Cohesion: 0.13
Nodes (16): AppOptions, buildApp(), fastify, connectionTimeoutMs(), createPool(), pingDatabase(), IdentityResolver, checkHealth() (+8 more)

### Community 71 - "Community 71"
Cohesion: 0.09
Nodes (12): SfxManifest, SfxTrigger, Sfx, ClickButton(), manifest, useSfx(), FakeAudioContext, FakeGainNode (+4 more)

### Community 72 - "Community 72"
Cohesion: 0.10
Nodes (14): InspectStore, Listener, OpenRequestListener, ShaftInspect, receive(), storeWithThreeUnits(), unitData(), UnitInspect (+6 more)

### Community 73 - "Community 73"
Cohesion: 0.09
Nodes (27): entry(), isRecord(), addCarMotion(), addCondoSaleRecord(), addGuardEventState(), addHallQueues(), addHotelRooms(), addLastWeddingDay() (+19 more)

### Community 74 - "Community 74"
Cohesion: 0.17
Nodes (26): isNullOr(), isStep(), isStringList(), isUnitId(), malformed(), readActiveEvent(), readActiveEvents(), readBombCell() (+18 more)

### Community 75 - "Community 75"
Cohesion: 0.15
Nodes (22): createTowerFor(), findTowerSummary(), firstRow(), insertTower(), inTransaction(), randomSeed(), randomSeedOtherThan(), resetTowerOf() (+14 more)

### Community 76 - "Community 76"
Cohesion: 0.14
Nodes (21): burnEveryHitUnit(), DamagedTower, expectNoReferenceTo(), firstPersonOf(), unitOf(), burnCell(), FireDamage, moveOffRuins() (+13 more)

### Community 77 - "Community 77"
Cohesion: 0.15
Nodes (22): emitNews(), dayOf(), isNewsAllowed(), NewsMemory, newsScopeValue(), newsSlot(), NewsTarget, rememberNews() (+14 more)

### Community 78 - "Community 78"
Cohesion: 0.19
Nodes (18): hashPassword(), verifyAgainstUnknownUser(), verifyPassword(), authRoutes(), AuthRoutesOptions, MESSAGES, parseCredentials(), sendError() (+10 more)

### Community 79 - "Community 79"
Cohesion: 0.19
Nodes (21): boundsError(), buildTransport(), claimLandingCells(), footprintError(), freeLandingRuns(), hasStructureAcross(), isLimitReached(), isTransportPart() (+13 more)

### Community 80 - "Community 80"
Cohesion: 0.08
Nodes (23): CUSTOMER_ARRIVAL, CUSTOMER_STAY_MINUTES, FAST_FOOD_HOURS, HOTEL_BOOKING_ROLL_MINUTE, HOTEL_CHECK_OUT_LEAVE, HOTEL_DAY_OUT_LEAVE, HOTEL_DAY_OUT_RETURN, HOTEL_EVENING_OUTING (+15 more)

### Community 81 - "Community 81"
Cohesion: 0.17
Nodes (19): autoFloorColumns(), buildUnit(), isFootprintFree(), placeableDefinition(), unitPrice(), zoneError(), ESCALATOR_FLOOR_UNITS, escalatorLevels() (+11 more)

### Community 82 - "Community 82"
Cohesion: 0.17
Nodes (23): unitLevels(), activeBombThreat(), blastColumns(), blastLevels(), bombCandidates(), canOpenBombThreat(), destroyUnit(), drawBombCell() (+15 more)

### Community 83 - "Community 83"
Cohesion: 0.14
Nodes (18): LOG_LEVELS, LogLevel, readAllowedOrigins(), readAuthAttemptsPerMinute(), readBoolean(), readConfig(), readLogLevel(), readMigrateOnStart() (+10 more)

### Community 84 - "Community 84"
Cohesion: 0.13
Nodes (15): progressSince(), countDrawCalls(), DRAW_METHODS, DrawCall, FrameMeter, FrameReport, FrameSample, ChromeMemory (+7 more)

### Community 85 - "Community 85"
Cohesion: 0.20
Nodes (21): frameOf(), boardFromQueue(), dropEmptyStops(), fullQueueSurcharge(), hallCallAge(), isQueueFull(), joinQueue(), leaveQueues() (+13 more)

### Community 86 - "Community 86"
Cohesion: 0.13
Nodes (18): isVipStay(), condoPopulation(), COUNTED_VENUE_TYPES, hotelPopulation(), HotelRoomType, isHotelRoomType(), officePopulation(), PopulationBreakdown (+10 more)

### Community 87 - "Community 87"
Cohesion: 0.19
Nodes (22): writableTripLedger(), addFlight(), addFullQueueEvent(), boardCar(), clearParts(), createNightReset(), field(), finishRide() (+14 more)

### Community 88 - "Community 88"
Cohesion: 0.10
Nodes (6): Footprint, GhostInput, RunInput, Preview, Stage, StageHostProps

### Community 89 - "Community 89"
Cohesion: 0.20
Nodes (14): getServerInfo(), ServerInfo, evaluateUnit(), gradeOfScore(), UnitEvaluation, UnitGrade, unitScore(), averageStress() (+6 more)

### Community 90 - "Community 90"
Cohesion: 0.25
Nodes (19): beginSearching(), guardNumbers(), holdsUnitOtherThanLobby(), nearestUnsearched(), pickLevel(), releaseLevel(), runBombSearch(), searchableLevels() (+11 more)

### Community 91 - "Community 91"
Cohesion: 0.18
Nodes (20): isVenueType(), addPayoutVisit(), amountFor(), cinemaShowAt(), countingSteps(), countsVisitsNow(), countVenueVisit(), customersOf() (+12 more)

### Community 92 - "Community 92"
Cohesion: 0.13
Nodes (13): COMMERCE_AND_ENTERTAINMENT, CONDO_SALE_PRICE, DAILY_INCOME_BRACKETS, HOTEL_NIGHTLY_PRICE, HOTEL_ROOM_NOISE, HOTEL_STAY_NIGHTS, GDD_UNIT_TABLE, GddUnitRow (+5 more)

### Community 93 - "Community 93"
Cohesion: 0.16
Nodes (19): BLOCKED_NEWS, CheckWindow, countUnits(), failedIn(), isMet(), isUsableSuite(), isWeekday(), nextCheckWindowStart() (+11 more)

### Community 94 - "Community 94"
Cohesion: 0.19
Nodes (16): answerEvent(), endPaidBombThreat(), answerDecision(), AnswerResult, closeDecision(), closeWithDefault(), DECISION_RULES, DecisionRule (+8 more)

### Community 95 - "Community 95"
Cohesion: 0.15
Nodes (12): atStep(), bombOf(), officeTower(), rollAtNine(), threatAt(), threatened(), advance(), eventsPhase (+4 more)

### Community 96 - "Community 96"
Cohesion: 0.12
Nodes (14): alert, daily, DIALOG_MESSAGE_IDS, DialogMessageId, MESSAGE_IDS, MessageId, NEWS_IDS, NEWS_RULES (+6 more)

### Community 97 - "Community 97"
Cohesion: 0.15
Nodes (12): SoundSettings, SoundSettingsControl, useSoundSettings(), GameMenu(), GameMenuProps, MenuItem, SoundItems(), Harness() (+4 more)

### Community 98 - "Community 98"
Cohesion: 0.22
Nodes (16): cappedStress(), countedWait(), emptyTripParts(), finishedTripStress(), longTripExtra(), partsSum(), RideStress, slowFloors() (+8 more)

### Community 99 - "Community 99"
Cohesion: 0.23
Nodes (16): assertMerged(), assertSortedAndDisjoint(), isLobbyHeight(), readColumns(), readGrid(), readLevels(), readMainLobbyHeight(), readOccupant() (+8 more)

### Community 100 - "Community 100"
Cohesion: 0.22
Nodes (16): addBombCell(), isElevatorCar(), isHallCall(), isQueueEntry(), isRiderTrip(), isShaft(), isStopQueues(), isFloorPurchase() (+8 more)

### Community 101 - "Community 101"
Cohesion: 0.24
Nodes (3): codeAfter(), prefixOf(), TripPlanner

### Community 102 - "Community 102"
Cohesion: 0.12
Nodes (14): CellRangeSchema, DecisionKindSchema, EvaluationSchema, HotelRoomStateSchema, LobbyHeightSchema, MoneyReasonSchema, MoneySchema, PersonEntityId (+6 more)

### Community 103 - "Community 103"
Cohesion: 0.22
Nodes (10): applyMigration(), assertAppliedUnchanged(), checksumOf(), loadMigrations(), migrateDatabase(), MigrateOptions, Migration, MIGRATIONS_DIRECTORY (+2 more)

### Community 104 - "Community 104"
Cohesion: 0.17
Nodes (11): ids(), noRouteOutcome, RoutePlan, first(), Flight, NO_EXTRA_FLIGHTS, tower(), towerA() (+3 more)

### Community 105 - "Community 105"
Cohesion: 0.26
Nodes (15): burningLevels(), guardNumbers(), guardsOnFront(), guardsOnLevel(), isBurning(), isMinuteTick(), levelNeedingGuards(), moveGuardsOffFront() (+7 more)

### Community 106 - "Community 106"
Cohesion: 0.20
Nodes (13): StateMigrationError, readCategoryTotals(), readLedger(), readMoney(), readWeekTotals(), isNonNegativeInteger(), readLastWeddingDay(), readStars() (+5 more)

### Community 107 - "Community 107"
Cohesion: 0.26
Nodes (10): counterKey(), isWalkedLeg(), pack(), ridesIn(), RunByX, RunOption, withinCodeBudget(), withoutEnd() (+2 more)

### Community 108 - "Community 108"
Cohesion: 0.19
Nodes (14): CAR_DIRECTIONS, PERSON_KINDS, CAR_DOORS, CarFields, entityNumber(), FACINGS, PackedCar, PackedCarSchema (+6 more)

### Community 109 - "Community 109"
Cohesion: 0.16
Nodes (12): COMMAND_TYPES, ElevatorSchedule, NameSchema, band, car, finances, person, sampleClientMessages (+4 more)

### Community 110 - "Community 110"
Cohesion: 0.29
Nodes (14): readUnitLedger(), fail(), isIntegerArray(), isNumberArray(), isStrictlyIncreasing(), readFacing(), readFollowed(), readIds() (+6 more)

### Community 111 - "Community 111"
Cohesion: 0.24
Nodes (10): AuthRateLimitOptions, forgetIdleLimiters(), LIMITED_PATHS, registerAuthRateLimit(), registerSecurityHeaders(), SECURITY_HEADERS, isSameHost(), OriginCheckOptions (+2 more)

### Community 112 - "Community 112"
Cohesion: 0.31
Nodes (11): InfoMessage, isNewTower(), messagesForEvents(), STAR_DIALOG_RATINGS, starsUpMessage(), towerRankMessage(), unitsUnlockedAt(), welcomeMessage() (+3 more)

### Community 113 - "Community 113"
Cohesion: 0.30
Nodes (12): callAt(), Car, carOf(), loadRiders(), morningRush(), openingPhase(), run(), runTo() (+4 more)

### Community 114 - "Community 114"
Cohesion: 0.29
Nodes (6): legCost(), previousLegOf(), cellKey(), neighbourCells(), kindsAt(), UserClass

### Community 115 - "Community 115"
Cohesion: 0.15
Nodes (12): CapacityRole, ElevatorStopRule, FloorUse, PlacementFlags, PlacementZone, PriceTable, SHAFT_TYPES, StarDependentAmount (+4 more)

### Community 116 - "Community 116"
Cohesion: 0.29
Nodes (10): changedById(), changedOverlays(), changedStructure(), DeltaResult, diffSnapshots(), needsFreshSnapshot(), definedKeys(), sameArrays() (+2 more)

### Community 117 - "Community 117"
Cohesion: 0.28
Nodes (4): SfxCuePlayer, SfxCues, SfxHandle, createSfx()

### Community 118 - "Community 118"
Cohesion: 0.19
Nodes (8): noisyWith(), Placement, unitById(), runCheckAt(), TowerSetup, towerWith(), NoiseRule, UnitType

### Community 119 - "Community 119"
Cohesion: 0.27
Nodes (12): levelOffset(), levelsBetween(), occupy(), placeFlight(), placeFloors(), placeLobby(), placeUnit(), PlannedFloors (+4 more)

### Community 120 - "Community 120"
Cohesion: 0.29
Nodes (8): unitAt(), bindUnitClicks(), ClickStage, InspectWindowOpeners, shaftAt(), office, setup(), shaft

### Community 121 - "Community 121"
Cohesion: 0.24
Nodes (9): at(), BOUNDARIES, engine, expectedAmount(), runThroughPayout(), VENUE_TYPES, VenueType, visit() (+1 more)

### Community 122 - "Community 122"
Cohesion: 0.27
Nodes (7): ERROR_CODES, isErrorCode(), SOCKET_ERROR_CODES, ErrorCodeSchema, ServerErrorCode, ServerErrorCodeSchema, SocketErrorCodeSchema

### Community 123 - "Community 123"
Cohesion: 0.42
Nodes (9): capacityOf(), condoDetails(), hotelDetails(), housekeepingDetails(), leaseDetails(), ShaftInspection, UnitDetails, UnitInspection (+1 more)

### Community 124 - "Community 124"
Cohesion: 0.40
Nodes (9): floorsOf(), gapBetween(), isNoisy(), isSourceFor(), lastColumn(), noisyUnitIds(), sharesLevel(), unitsByLevel() (+1 more)

### Community 125 - "Community 125"
Cohesion: 0.47
Nodes (7): agreesWithin1Pixel(), BoxSize, CanvasSize, canvasSizeFromCssPixels(), canvasSizeFromDevicePixels(), canvasSizeFromObservedBox(), validRatio()

### Community 126 - "Community 126"
Cohesion: 0.33
Nodes (7): isOutsideTower(), OFFICE_WORKER_KIND, officeWorkerIsOutside(), RESIDENT_KIND, residentIsOutside(), officeTrip(), isOnTrek()

### Community 127 - "Community 127"
Cohesion: 0.43
Nodes (7): followPersonCommand(), outcomeOf(), unfollowPersonCommand(), parseEntityNumber(), parsePersonId(), unfollowPerson(), CommandOutcome

### Community 128 - "Community 128"
Cohesion: 0.38
Nodes (3): login(), post(), register()

### Community 129 - "Community 129"
Cohesion: 0.33
Nodes (5): SfxFormat, FileFetcher, GESTURE_EVENTS, SfxPlayerOptions, SILENT

### Community 130 - "Community 130"
Cohesion: 0.43
Nodes (6): idNumber(), byIdNumber(), summarizeTower(), TowerSummary, BuiltTower, EntityId

### Community 131 - "Community 131"
Cohesion: 0.33
Nodes (4): AuthErrorBody, credentialsSchema, passwordSchema, usernameSchema

### Community 132 - "Community 132"
Cohesion: 0.70
Nodes (4): disconnectedUnits(), isVisitedFromOutside(), spacesWithoutRamp(), unitsWithoutRoute()

## Knowledge Gaps
- **521 isolated node(s):** `fastify`, `MESSAGES`, `AuthRoutesOptions`, `UserRow`, `CalibrationRecord` (+516 more)
  These have ≤1 connection - possible missing edges or undocumented components.
- **3 thin communities (<3 nodes) omitted from report** — run `graphify query` to explore isolated nodes.

## Suggested Questions
_Questions this graph is uniquely positioned to answer:_

- **Why does `Level` connect `Community 52` to `Perf Benchmarks`, `Client Store & Demo`, `Community 130`, `Condos`, `Transport Graph Tests`, `Build Transport Tests`, `Command API`, `Keyboard Input`, `Resident Routines`, `Housekeeping Maids`, `Calendar & Time`, `Shaft Building`, `Trek & Riders`, `Floor & Lobby Building`, `Office Routine`, `Preview Tool`, `Unit Window UI`, `Structure Layer`, `Elevator Draft`, `Santa Events`, `Tower Content`, `Memory Store`, `Community 40`, `Community 43`, `Community 44`, `Community 45`, `Community 49`, `Community 50`, `Community 51`, `Community 56`, `Community 63`, `Community 65`, `Community 66`, `Community 67`, `Community 74`, `Community 76`, `Community 77`, `Community 79`, `Community 81`, `Community 82`, `Community 85`, `Community 87`, `Community 88`, `Community 90`, `Community 94`, `Community 95`, `Community 104`, `Community 105`, `Community 113`, `Community 114`, `Community 118`, `Community 119`?**
  _High betweenness centrality (0.054) - this node is a cross-community bridge._
- **Why does `TowerState` connect `Memory Store` to `Perf Benchmarks`, `Hotel Guest Trips`, `Condos`, `Transport Graph Tests`, `Build Transport Tests`, `Community 130`, `Community 132`, `Money & Finances`, `Resident Routines`, `Housekeeping Maids`, `Calendar & Time`, `Inspect Tests`, `Shaft Building`, `Customers`, `Real-time Loop`, `Fake Socket Testing`, `Floor & Lobby Building`, `Office Routine`, `Hotel System`, `Sim State & Step`, `Client Events & Snapshot`, `Toolbar`, `Santa Events`, `Server App & Saves`, `Connection Registry`, `Community 40`, `Community 41`, `Community 43`, `Community 44`, `Community 45`, `Community 47`, `Community 50`, `Community 52`, `Community 53`, `Community 63`, `Community 65`, `Community 66`, `Community 67`, `Community 75`, `Community 76`, `Community 77`, `Community 79`, `Community 81`, `Community 82`, `Community 85`, `Community 86`, `Community 87`, `Community 90`, `Community 91`, `Community 93`, `Community 94`, `Community 95`, `Community 101`, `Community 104`, `Community 113`, `Community 118`, `Community 119`, `Community 121`, `Community 123`, `Community 124`?**
  _High betweenness centrality (0.040) - this node is a cross-community bridge._
- **Why does `t()` connect `Unit Window UI` to `Elevator Draft`, `Community 97`, `Avisos Window`, `Toolbar`, `Tower Content`, `UI Kit Demo`, `Keyboard Input`, `Auth API`, `Community 46`, `Inspect Tests`, `Community 48`, `Community 112`, `Window Focus UI`, `Preview Tool`, `Community 57`?**
  _High betweenness centrality (0.018) - this node is a cross-community bridge._
- **What connects `fastify`, `MESSAGES`, `AuthRoutesOptions` to the rest of the system?**
  _521 weakly-connected nodes found - possible documentation gaps or missing edges._
- **Should `Perf Benchmarks` be split into smaller, more focused modules?**
  _Cohesion score 0.03650137741046832 - nodes in this community are weakly interconnected._
- **Should `Client Store & Demo` be split into smaller, more focused modules?**
  _Cohesion score 0.053989488772097464 - nodes in this community are weakly interconnected._
- **Should `Hotel Guest Trips` be split into smaller, more focused modules?**
  _Cohesion score 0.06378404204491162 - nodes in this community are weakly interconnected._