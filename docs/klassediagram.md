# Compliance-tracker – Klassediagram

Senest opdateret: 2026-11-27

Klassediagrammet bygger på [domænemodellen](domaenemodel.md) og viser modellagets klasser med attributter, datatyper og associationer. **Metoder tilføjes løbende**, når en user story kræver dem, og opdateres i samme pull request som koden. Reglerne, som metoderne skal håndhæve, står i domænemodellen.

Koden er på engelsk; se ordlisten nederst.

## Notation

| Tegn | Betydning | I C# |
|---|---|---|
| `-` | privat | `private` felt (eller property med `private set`) |
| `+` | offentlig | `public` |
| `Type?` | kan være tom | nullable type |
| `$` | statisk | `static` metode |
| `-->` | har et felt af typen | felt eller property |
| `..>` | bruger typen | parameter, returtype eller lokal variabel |

## Diagrammer

Diagrammet er delt i seks, fordi GitHub ikke kan tegne et Mermaid-diagram over 50.000 tegn. En klasse, der vises uden felter i et diagram, er tegnet fuldt i et af de andre.

### Organisation, brugere og leverandører

```mermaid
classDiagram
  direction TB
  %% ================= Organisation og brugere =================
  class Organization {
    -shareAiFeedback: bool
    -shareAiFeedbackSince: DateTime?
    -id: Guid
    -name: string
    -cvr: string
    -sector: Sector
    -size: OrganizationSize
    -country: string
    -industry: Industry?
    -productsUseAi: bool
    -users: List~User~
    -projects: List~Project~
    -frameworks: List~OrganizationFramework~
    -riskApproverRoles: List~UserRole~
    -hidesIsmsGuide: bool
    -accessLogStartsOn: DateOnly?
    -accessLogRetentionMonths: int
    +Create(name: string, cvr: string, sector: Sector?, size: OrganizationSize?, creator: UserIdentity)$ Organization
    +IsRiskApprover(role: UserRole) bool
    +SetRiskApproverRoles(roles: List~UserRole~) List~UserRole~
    +SetIsmsGuideHidden(hidden: bool)
    +IsAccessLogOn(today: DateOnly) bool
    +TurnOnAccessLog(startsOn: DateOnly, retentionMonths: int, today: DateOnly)
    +TurnOffAccessLog()
    +Members: List~User~
    +RemoveMember(memberId: Guid, removedById: Guid, at: DateTime) User
    +Update(name: string, sector: Sector?, size: OrganizationSize?, userId: Guid) List~ProjectChange~
    +SetCountry(country: string, userId: Guid) bool
  }
  class User {
    -id: Guid
    -organizationId: Guid
    -externalId: string
    -name: string
    -email: string
    -role: UserRole
    -removedAt: DateTime?
    -removedById: Guid?
    +IsActive: bool
  }
  class UserIdentity {
    <<record>>
    +ExternalId: string
    +Name: string
    +Email: string
  }
  Organization "1" --> "0..*" Nis2Assessment : NIS2 checks
  Organization "1" --> "*" User : users
  Organization "1" --> "*" Project : projects
  Organization "1" --> "*" OrganizationFramework : frameworks
  Organization "1" --> "*" Invitation : invitations
  Organization "1" -- "*" Supplier
  %% ================= Roller og invitationer (US-009, US-010) =================
  class Permission {
    <<enumeration>>
    ManageMembers
    ManageAiSharing
    ManageFrameworks
    DecideCompliance
    EditProjects
    LinkWork
    ManageRisks
  }
  class RolePermissions {
    <<static>>
    +Can(role: UserRole, permission: Permission)$ bool
  }
  class Invitation {
    -id: Guid
    -organizationId: Guid
    -role: UserRole
    -tokenHash: string
    -createdById: Guid
    -expiresAt: DateTime
    -acceptedById: Guid?
    -acceptedAt: DateTime?
    -revokedAt: DateTime?
    +EnsureUsable(now: DateTime)
    +MarkAccepted(userId: Guid, at: DateTime)
    +Revoke(at: DateTime)
  }
  class MemberService {
    +ChangeRoleAsync(memberId: Guid, role: UserRole) Task
    +CreateInvitationAsync(role: UserRole) Task~string~
    +RevokeInvitationAsync(invitationId: Guid) Task
    +AcceptInvitationAsync(token: string) Task
  }
  class SystemAdminService {
    +ListOrganizationsAsync() Task
    +ChangeRoleAsync(organizationId: Guid, memberId: Guid, role: UserRole) Task
  }
  %% ================= Revisoradgang og påmindelser =================
  class AuditorGrant {
    -id: Guid
    -organizationId: Guid
    -projectId: Guid
    -email: string
    -from: DateOnly
    -until: DateOnly
    -invitationId: Guid
    -grantedById: Guid
    -grantedAt: DateTime
    -memberId: Guid?
    -revokedAt: DateTime?
    +IsRevoked: bool
    +Create(organizationId, projectId, email, from, until, today, invitationId, grantedById, at)$ AuditorGrant
    +IsActiveOn(day: DateOnly) bool
    +Accepted(memberId: Guid)
    +Revoke(at: DateTime)
  }
  AuditorGrant "*" --> "1" Project : read-only access to
  AuditorGrant "1" --> "1" Invitation : sent as
  class Reminder {
    -id: Guid
    -organizationId: Guid
    -userId: Guid
    -kind: ReminderKind
    -subjectId: Guid
    -due: DateTime
    -createdAt: DateTime
    -sentAt: DateTime?
    -attempts: int
    -lastError: string?
    +IsSent: bool
    +ShouldTry: bool
    +Create(organizationId, userId, kind, subjectId, due, at)$ Reminder
    +IsFor(userId, kind, subjectId, due) bool
    +Sent(at: DateTime)
    +Failed(error: string)
  }
  class ReminderKind {
    <<enumeration>>
    EvidenceExpires
    FindingDue
    ApprovalWaiting
    ReportingDeadline
    SupplierEvidenceExpires
  }
  Reminder --> ReminderKind
  Reminder "*" --> "1" User : to
  %% ================= Log =================
  class ActivityGroup {
    <<enumeration>>
    SignIn
    Members
    Organisation
    Frameworks
    Projects
    WorkItems
    Requirements
    Evidence
    Risks
    Ai
  }
  class ActivityLogQuery {
    -search: string?
    -from: DateOnly?
    -to: DateOnly?
    -group: ActivityGroup?
    -userId: Guid?
    -systemOnly: bool
    -sort: ActivitySort
    -page: int
  }
  class ActivityLogEntry {
    -id: Guid
    -organizationId: Guid
    -userId: Guid?
    -action: ActivityAction
    -subjectId: Guid?
    -details: string?
    -occurredAt: DateTime
    -previousHash: string?
    -hash: string?
    +Seal(previousHash: string?) void
  }
  class ActivityLogChain {
    <<static>>
    +HashOf(entry: ActivityLogEntry, previousHash: string?) string
    +Verify(entriesInOrder: IEnumerable~ActivityLogEntry~) ChainCheck
  }
  class ChainCheck {
    +Checked: int
    +WithoutFingerprint: int
    +FirstBroken: ActivityLogEntry?
    +IsIntact: bool
  }
  ActivityLogChain ..> ActivityLogEntry
  ActivityLogChain ..> ChainCheck
  ActivityLogEntry "*" --> "1" Organization
  class PageVisit {
    -id: Guid
    -organizationId: Guid
    -userId: Guid
    -role: UserRole
    -projectId: Guid?
    -kind: VisitKind
    -itemId: Guid?
    -tab: string?
    -title: string
    -startedAt: DateTime
    -lastSeenAt: DateTime
    -secondsSpent: int
    -visible: bool
    -ended: bool
    +Start(organizationId: Guid, userId: Guid, role: UserRole, projectId: Guid?, kind: VisitKind, itemId: Guid?, tab: string?, title: string, at: DateTime)$ PageVisit
    +SignOfLife(now: DateTime, visible: bool) bool
    +End(now: DateTime) bool
    +IsOver(now: DateTime) bool
    +IsOnPage(now: DateTime) bool
  }
  class VisitKind {
    <<enumeration>>
    Tab
    Risk
    SecurityEvent
    Evidence
    Report
    AuditPackage
    Supplier
    Approval
  }
  class AccessLogRules {
    <<static>>
    +CanSee(role: UserRole) bool
    +DeleteBefore(now: DateTime, retentionMonths: int) DateTime
    +TotalTime(visits: IEnumerable~PageVisit~) TimeSpan
  }
  PageVisit "*" --> "1" Organization
  PageVisit "*" --> "1" User
  PageVisit "*" --> "0..1" Project
  PageVisit --> VisitKind
  AccessLogRules ..> PageVisit
  ActivityLogEntry "*" --> "1" User
  %% ================= ISMS-scope (US-208) =================
  class IsmsScope {
    -id: Guid
    -organizationId: Guid
    -text: string
    -locations: string?
    -departments: string?
    -internalIssues: string?
    -externalIssues: string?
    -ownerId: Guid?
    -nextReviewOn: DateOnly?
    -version: int
    -approvedAt: DateTime?
    -approvedById: Guid?
    -changedAt: DateTime
    -projects: List~ScopedProject~
    +ChangedSinceApproval: bool
    +Create(organizationId, at)$ IsmsScope
    +Describe(text, locations, departments, internalIssues, externalIssues, ownerId, nextReviewOn, at) List~string~
    +Include(projectId, at) bool
    +Exclude(projectId, reason, at) bool
    +StateOf(projectId) ScopeState
    +Approve(userId, at) int
    +IsReviewOverdue(today) bool
  }
  class ScopedProject {
    -id: Guid
    -scopeId: Guid
    -projectId: Guid
    -isInside: bool
    -reason: string?
  }
  class ScopeState {
    <<enumeration>>
    Inside
    Outside
    NotDecided
  }
  class InterestedParty {
    -id: Guid
    -organizationId: Guid
    -name: string
    -kind: InterestedPartyKind
    -requirements: List~PartyRequirement~
    -createdAt: DateTime
    -removedAt: DateTime?
    +IsActive: bool
    +Handled: int
    +Create(organizationId, name, kind, requirements, at)$ InterestedParty
    +Change(name, kind, requirements)
    +Remove(at)
  }
  class PartyRequirement {
    <<record>>
    +Text: string
    +Handled: bool
    +Order: int
  }
  class InterestedPartyKind {
    <<enumeration>>
    Customer
    Authority
    Supplier
    Employees
    Owners
    Other
  }
  class IsmsScopeService {
    +ViewAsync() IsmsScopeView
    +DescribeAsync(input)
    +IncludeAsync(projectId)
    +ExcludeAsync(projectId, reason)
    +ApproveAsync() int
    +PdfAsync() ReportFile
    +LockAsync() ReportSnapshot
    +AddPartyAsync(name, kind, requirements) InterestedParty
    +ChangePartyAsync(partyId, name, kind, requirements)
    +RemovePartyAsync(partyId)
  }
  IsmsScope "1" --> "1" Organization
  IsmsScope "1" *-- "*" ScopedProject : projects
  ScopedProject "*" --> "1" Project
  IsmsScope ..> ScopeState
  InterestedParty "*" --> "1" Organization
  InterestedParty "1" *-- "*" PartyRequirement : requirements (JSON)
  IsmsScopeService --> IIsmsScopeRepository
  IsmsScopeService ..> ReportService : locks the PDF

  %% ================= Aktiver (US-214) =================
  class Asset {
    -id: Guid
    -organizationId: Guid
    -name: string
    -kind: AssetKind
    -description: string?
    -ownerId: Guid
    -classification: string
    -holdsPersonalData: bool
    -projectIds: List~Guid~
    -supplierIds: List~Guid~
    -riskIds: List~Guid~
    -createdAt: DateTime
    -removedAt: DateTime?
    +IsActive: bool
    +Create(organizationId, name, kind, ownerId, classification, holdsPersonalData, description, scheme, at)$ Asset
    +Change(name, kind, ownerId, classification, holdsPersonalData, description, scheme) List~string~
    +Link(projectIds, supplierIds, riskIds) bool
    +HasOwner(activeMemberIds) bool
    +Remove(at)
  }
  class AssetKind {
    <<enumeration>>
    Information
    Software
    Hardware
    Service
    People
    Location
  }
  class ClassificationScheme {
    -id: Guid
    -organizationId: Guid
    -levels: List~string~
    +Create(organizationId)$ ClassificationScheme
    +Change(levels, inUse) bool
    +Find(level) string?
    +RankOf(level) int
    +Highest(levels) string?
  }
  class AssetService {
    +ViewAsync(filter) AssetsView
    +AddAsync(input) Asset
    +ChangeAsync(assetId, input)
    +RemoveAsync(assetId)
    +ChangeSchemeAsync(levels)
    +ImportAsync(fileName, content) int
    +ExcelAsync(filter) ReportFile
    +ForRiskAsync(riskId) RiskAssets
    +BySupplierAsync() Dictionary
  }
  Asset "*" --> "1" Organization
  Asset ..> AssetKind
  Asset ..> ClassificationScheme : classification is one of its levels
  Asset "*" --> "*" Project : projectIds
  Asset "*" --> "*" Supplier : supplierIds
  Asset "*" --> "*" Risk : riskIds
  ClassificationScheme "0..1" --> "1" Organization
  AssetService --> IAssetRepository
  AssetService ..> ISpreadsheetWriter : Excel

  %% ================= Afvigelser (US-212) =================
  class Nonconformity {
    -id: Guid
    -organizationId: Guid
    -title: string
    -description: string?
    -source: NonconformitySource
    -sourceId: Guid?
    -severity: NonconformitySeverity
    -correction: string?
    -cause: string?
    -action: string?
    -actionOwnerId: Guid?
    -actionDueOn: DateOnly?
    -actionDoneAt: DateTime?
    -checkedOn: DateOnly?
    -checkedById: Guid?
    -checkResult: string?
    -status: NonconformityStatus
    -failedActions: List~FailedAction~
    -raisedById: Guid
    -raisedAt: DateTime
    -closedAt: DateTime?
    +IsClosed: bool
    +Raise(organizationId, title, description, source, sourceId, severity, raisedById, at)$ Nonconformity
    +Analyse(correction, cause) List~string~
    +PlanAction(action, ownerId, dueOn, today)
    +MarkActionDone(at)
    +Check(result, effective, checkedOn, checkedById, at) bool
    +Close()
    +Reopen(reason, on)
    +IsOverdue(today) bool
  }
  class NonconformityStatus {
    <<enumeration>>
    Open
    ActionPlanned
    ActionDone
    Effective
  }
  class NonconformitySource {
    <<enumeration>>
    InternalAudit
    ExternalAudit
    SecurityEvent
    MissedDeadline
    Complaint
    ManagementReview
    Other
  }
  class FailedAction {
    <<record>>
    +Action: string
    +CheckedOn: DateOnly
    +Result: string
  }
  class NonconformityService {
    +ViewAsync(filter) NonconformitiesView
    +RaiseAsync(title, description, source, severity, origin) Nonconformity
    +AnalyseAsync(id, correction, cause)
    +PlanActionAsync(id, action, ownerId, dueOn)
    +MarkActionDoneAsync(id)
    +CheckAsync(id, result, effective) bool
    +CloseAsync(id)
    +ReopenAsync(id, reason)
  }
  Nonconformity "*" --> "1" Organization
  Nonconformity ..> NonconformityStatus
  Nonconformity ..> NonconformitySource
  Nonconformity "1" *-- "*" FailedAction : failedActions (JSON)
  Nonconformity "*" --> "0..1" AuditFinding : sourceId
  Nonconformity "*" --> "0..1" SecurityEvent : sourceId
  NonconformityService --> INonconformityRepository

  %% ================= Sikkerhedsmål (US-209) =================
  class SecurityObjective {
    -id: Guid
    -organizationId: Guid
    -text: string
    -ownerId: Guid
    -measure: TrackerMeasure?
    -target: decimal
    -unit: string
    -direction: ObjectiveDirection
    -frequency: ObjectiveFrequency
    -dueOn: DateOnly?
    -createdAt: DateTime
    -removedAt: DateTime?
    -measurements: List~Measurement~
    +IsManual: bool
    +Last: Measurement?
    +State: ObjectiveState
    +Create(organizationId, text, ownerId, measure, target, unit, direction, frequency, dueOn, at)$ SecurityObjective
    +Change(text, ownerId, target, unit, direction, frequency, dueOn) List~string~
    +Record(value, on, byId, note, at) Measurement
    +IsDueForMeasurement(today) bool
    +StateOf(value) ObjectiveState
    +Remove(at)
  }
  class Measurement {
    -id: Guid
    -objectiveId: Guid
    -on: DateOnly
    -value: decimal
    -byId: Guid?
    -note: string?
    -at: DateTime
    +ByTracker: bool
  }
  class TrackerMeasure {
    <<enumeration>>
    RequirementCoverage
    EvidenceCoverage
    OpenHighRisks
    OverdueRiskActions
    OpenNonconformities
    OpenSecurityEvents
  }
  class ObjectiveState {
    <<enumeration>>
    NotMeasured
    OnTarget
    CloseToTarget
    OffTarget
  }
  class TrackerMeasures {
    +MeasureAsync(organizationId, measure, today) decimal?
  }
  class ObjectiveService {
    +ViewAsync() ObjectivesView
    +AddAsync(input) SecurityObjective
    +ChangeAsync(objectiveId, input)
    +RemoveAsync(objectiveId)
    +RecordAsync(objectiveId, value, note)
    +MeasureDueAsync() int
  }
  SecurityObjective "*" --> "1" Organization
  SecurityObjective "1" *-- "*" Measurement : measurements
  SecurityObjective ..> TrackerMeasure
  SecurityObjective ..> ObjectiveState
  ObjectiveService --> ISecurityObjectiveRepository
  ObjectiveService --> TrackerMeasures
  TrackerMeasures ..> ComplianceQueries : coverage per organisation
  TrackerMeasures ..> IsmsScope : only projects inside

  %% ================= Internt auditprogram (US-211) =================
  class AuditProgramme {
    -id: Guid
    -organizationId: Guid
    -startsOn: DateOnly
    -years: int
    -controlOwners: List~ControlOwner~
    -audits: List~PlannedAudit~
    +EndsOn: DateOnly
    +Create(organizationId, startsOn, years)$ AuditProgramme
    +Change(startsOn, years)
    +SetOwner(code, ownerId)
    +OwnerOf(code) Guid?
    +Plan(on, clauses, controls, projectIds, auditorId, auditorName, auditorLabel, reason) PlannedAudit
    +Remove(auditId) PlannedAudit
    +Coverage(controls) List
    +ControlCode(text)$ string?
  }
  class PlannedAudit {
    -id: Guid
    -programmeId: Guid
    -on: DateOnly
    -clauses: List~string~
    -controls: List~string~
    -projectIds: List~Guid~
    -auditorId: Guid?
    -auditorName: string?
    -impartialityReason: string?
    -recordedAuditId: Guid?
    +IsDone: bool
    +Covers(item) bool
    +IsOverdue(today) bool
    +MarkDone(recordedAuditId)
  }
  class ControlOwner {
    <<record>>
    +Code: string
    +OwnerId: Guid
  }
  class CoverageState {
    <<enumeration>>
    Missing
    Planned
    Done
  }
  class AuditProgrammeService {
    +ViewAsync() AuditProgrammeView
    +SetCycleAsync(startsOn, years)
    +SetOwnerAsync(code, ownerId)
    +PlanAsync(on, clauses, controls, projectIds, auditorId, auditorName, reason) PlannedAudit
    +RemoveAsync(plannedId)
    +LinkAsync(plannedId, recordedAuditId) int
  }
  AuditProgramme "0..1" --> "1" Organization
  AuditProgramme "1" *-- "*" PlannedAudit : audits
  AuditProgramme "1" *-- "*" ControlOwner : controlOwners (JSON)
  PlannedAudit "0..1" --> "0..1" Audit : recordedAuditId
  AuditProgrammeService --> IAuditProgrammeRepository
  AuditProgrammeService ..> StatementOfApplicabilityQueries : applicable controls
  AuditProgrammeService ..> Nonconformity : findings become

  %% ================= Kompetencer og awareness (US-213) =================
  class Competence {
    -id: Guid
    -organizationId: Guid
    -name: string
    -renewalMonths: int?
    -requiredRoles: List~UserRole~
    -forPeopleWithoutUser: bool
    -removedAt: DateTime?
    +Create(organizationId, name, renewalMonths, roles, forPeopleWithoutUser, at)$ Competence
    +IsRequiredFor(role) bool
    +ValidUntil(trainedOn) DateOnly?
    +Remove(at)
  }
  class StaffPerson {
    -id: Guid
    -organizationId: Guid
    -name: string
    -removedAt: DateTime?
    +Create(organizationId, name, at)$ StaffPerson
    +Remove(at)
  }
  class TrainingRecord {
    -id: Guid
    -competenceId: Guid
    -userId: Guid?
    -staffPersonId: Guid?
    -trainedOn: DateOnly
    -validUntil: DateOnly?
    -evidence: string?
    +Create(organizationId, competence, userId, staffPersonId, trainedOn, evidence, recordedById, today, at)$ TrainingRecord
    +IsValidOn(day) bool
  }
  class PolicyAcknowledgement {
    -id: Guid
    -documentId: Guid
    -userId: Guid
    -version: string
    -confirmedAt: DateTime
    +Confirm(organizationId, documentId, userId, version, at)$ PolicyAcknowledgement
  }
  class CompetenceService {
    +ViewAsync() CompetenceView
    +AddCompetenceAsync(name, renewalMonths, roles, forPeopleWithoutUser) Competence
    +RecordTrainingAsync(competenceId, person, trainedOn, evidence)
    +ConfirmPolicyAsync(documentId)
    +ShareRead(policies, members, acknowledgements)$ decimal?
  }
  Competence "*" --> "1" Organization
  StaffPerson "*" --> "1" Organization
  TrainingRecord "*" --> "1" Competence
  TrainingRecord "*" --> "0..1" User
  TrainingRecord "*" --> "0..1" StaffPerson
  PolicyAcknowledgement "*" --> "1" OrganisationDocument
  PolicyAcknowledgement "*" --> "1" User
  CompetenceService --> ICompetenceRepository
  TrackerMeasures ..> CompetenceService : policies read

  %% ================= Årshjul (US-215) =================
  class RecurringTask {
    -id: Guid
    -organizationId: Guid
    -title: string
    -description: string?
    -interval: TaskInterval
    -ownerId: Guid
    -nextDueOn: DateOnly
    -controls: List~string~
    -evidenceNeeded: string?
    -suggestionKey: string?
    -removedAt: DateTime?
    -completions: List~TaskCompletion~
    +Create(organizationId, title, description, interval, ownerId, firstDueOn, controls, evidenceNeeded, suggestionKey, at)$ RecurringTask
    +Complete(doneOn, byId, note, evidenceDocumentId, today, at) TaskCompletion
    +IsOverdue(today) bool
    +DeadlinesUntil(until) List~DateOnly~
    +Next(due, interval)$ DateOnly
  }
  class TaskCompletion {
    -id: Guid
    -taskId: Guid
    -dueOn: DateOnly
    -doneOn: DateOnly
    -byId: Guid
    -note: string?
    -evidenceDocumentId: Guid?
    +WasLate: bool
  }
  class TaskSuggestion {
    <<record>>
    +Key: string
    +Title: string
    +Interval: TaskInterval
    +Controls: List~string~
    +Evidence: string?
    +Trigger: string?
    +For(applicableControls, accepted)$ List~TaskSuggestion~
  }
  class YearlyPlanService {
    +ViewAsync() YearlyPlanView
    +AddAsync(input) RecurringTask
    +AcceptSuggestionAsync(key, ownerId, firstDueOn) RecurringTask
    +CompleteAsync(taskId, doneOn, note, fileName, content) TaskCompletion
    +RaiseNonconformityAsync(taskId) Nonconformity
  }
  RecurringTask "*" --> "1" Organization
  RecurringTask "1" *-- "*" TaskCompletion : completions
  TaskCompletion "*" --> "0..1" OrganisationDocument : evidence
  YearlyPlanService --> IRecurringTaskRepository
  YearlyPlanService ..> OrganisationDocumentService : evidence to the controls
  YearlyPlanService ..> Nonconformity : overdue becomes

  %% ================= Ledelsens gennemgang (US-210) =================
  class ManagementReview {
    -id: Guid
    -organizationId: Guid
    -plannedOn: DateOnly
    -participants: List~string~
    -status: ReviewStatus
    -heldOn: DateOnly?
    -feedback: string?
    -improvements: string?
    -inputs: List~ReviewInput~
    -lockedAt: DateTime?
    -decisions: List~ReviewDecision~
    +Plan(organizationId, plannedOn, participants, at)$ ManagementReview
    +Change(plannedOn, participants)
    +Describe(feedback, improvements)
    +Hold(heldOn, inputs, today)
    +Decide(text, actionOwnerId, actionDueOn, at) ReviewDecision
    +Lock(at)
    +MarkActionDone(decisionId, at) ReviewDecision
    +ReviewIsDue(reviews, today)$ bool
  }
  class ReviewDecision {
    -id: Guid
    -reviewId: Guid
    -text: string
    -actionOwnerId: Guid?
    -actionDueOn: DateOnly?
    -actionDoneAt: DateTime?
    +IsOpen: bool
  }
  class ReviewInput {
    <<record>>
    +Clause: string
    +Title: string
    +Lines: List~string~
  }
  class ReviewStatus {
    <<enumeration>>
    Planned
    Held
    Locked
  }
  class ManagementReviewService {
    +ViewAsync(reviewId) ManagementReviewView
    +PlanAsync(plannedOn, participants) ManagementReview
    +HoldAsync(reviewId, heldOn)
    +DecideAsync(reviewId, text, actionOwnerId, actionDueOn)
    +LockAsync(reviewId)
    +Compose(facts)$ List~ReviewInput~
  }
  ManagementReview "*" --> "1" Organization
  ManagementReview "1" *-- "*" ReviewDecision : decisions
  ManagementReview "1" *-- "*" ReviewInput : inputs (JSON)
  ManagementReview ..> ReviewStatus
  ManagementReviewService --> IManagementReviewRepository
  ManagementReviewService ..> SecurityObjective : objectives
  ManagementReviewService ..> Nonconformity : nonconformities
  ManagementReviewService ..> AuditProgramme : audit results
  ManagementReviewService ..> ReportService : locks the PDF

  %% ================= ISMS-forsiden (US-216) =================
  class IsmsOverviewService {
    +ViewAsync() IsmsOverview
    +SetGuideHiddenAsync(hidden)
    +Week(items, today)$ (Week, Later)
    +Parts(facts, today)$ List~IsmsPart~
    +Guide(scope, policies, assets, risks, soa, objectives, plan)$ List~GuideStep~
    +Verb(title)$ string
  }
  class IsmsPart {
    <<record>>
    +Clause: string
    +Name: string
    +State: PartState
    +Missing: string?
    +Page: string
  }
  class WeekItem {
    <<record>>
    +Text: string
    +DueOn: DateOnly
    +Page: string
  }
  IsmsOverviewService ..> IsmsPart
  IsmsOverviewService ..> WeekItem
  IsmsOverviewService ..> RecurringTask : my week
  IsmsOverviewService ..> ManagementReview : status
  IsmsOverviewService ..> Organization : hidesIsmsGuide

  %% ================= AI-argument og dobbelt bekræftelse (US-221) =================
  class SuggestionArgument {
    <<record>>
    +Asks: string
    +Quote: string?
    +Missing: string
    +Confidence: string
    +Score: double
    +Models: string
    +MadeAt: DateTime
    +Rationale: string?
    +Build(code, title, score, quote, verdict, missing, rationale, models, promptVersion, madeAt)$ SuggestionArgument
    +ConfidenceOf(score, hasQuote)$ string
    +RequireConfirmed(argumentConfirmed)$
  }
  class SuggestionKind {
    <<enumeration>>
    Story
    Evidence
    EvidenceStory
    Measure
  }
  class SuggestionArgumentService {
    +ForAsync(projectId, kind, suggestionId) SuggestionConfirmation
  }
  SuggestionArgumentService ..> SuggestionArgument
  SuggestionArgumentService ..> MappingSuggestion
  SuggestionArgumentService ..> EvidenceLinkSuggestion
  SuggestionArgumentService ..> EvidenceStorySuggestion

  %% ================= NIS2-gap-analyse =================
  class GapAnswer {
    -id: Guid
    -organizationId: Guid
    -requirementCode: string
    -maturity: Maturity
    -comment: string?
    -answeredById: Guid
    -answeredRole: UserRole
    -answeredAt: DateTime
    -replacedAt: DateTime?
    +IsCurrent: bool
    +Create(organizationId, requirementCode, maturity, comment, answeredById, role, at)$ GapAnswer
    +ReplaceBy(newer: GapAnswer)
  }
  class Maturity {
    <<enumeration>>
    None
    AdHoc
    Defined
    Implemented
    Measured
  }
  class Question {
    <<record>>
    +Code: string
    +Text: string
  }
  GapAnswer "*" --> "1" Organization
  GapAnswer --> Maturity
  GapAnswer ..> Question : answers
  %% ================= Leverandører (US-191, US-207) =================
  class Supplier {
    -id: Guid
    -organizationId: Guid
    -name: string
    -criticality: SupplierCriticality
    -contact: string?
    -registrationNumber: string?
    -address: string?
    -country: string?
    -website: string?
    -securityEmail: string?
    +PrimaryContact: SupplierContact?
    +LacksSecurityContact: bool
    +ChangeCompany(registrationNumber, address, country, website, securityEmail) List~string~
    +AddContact(name, role, email, phone, primary, securityContact) SupplierContact
    +ChangeContact(contactId, name, role, email, phone, primary, securityContact) SupplierContact
    +RemoveContact(contactId: Guid) SupplierContact
  }
  class SupplierContact {
    -id: Guid
    -supplierId: Guid
    -name: string
    -role: string?
    -email: string?
    -phone: string?
    -isPrimary: bool
    -isSecurityContact: bool
  }
  Supplier "1" *-- "*" SupplierContact : contact persons
  class AuditReportFile {
    -auditId: Guid
    -contentType: string
    -content: byte[]
  }
  class SupplierEvidence {
    -id: Guid
    -supplierId: Guid
    -kind: SupplierEvidenceKind
    -title: string
    -validUntil: DateOnly?
    -fileName: string
    -contentType: string
    -sizeInBytes: long
    -sha256: string
    -addedById: Guid
    -addedAt: DateTime
    +IsValidOn(day: DateOnly) bool
  }
  class SupplierEvidenceKind {
    <<enumeration>>
    Certificate
    DataProcessingAgreement
    SecurityQuestionnaire
    AuditReport
    Contract
    Other
  }
  Supplier "1" *-- "*" SupplierEvidence : evidence
  SupplierEvidence --> SupplierEvidenceKind
```

### Services, repositories og AI-adaptere

```mermaid
classDiagram
  direction TB
  %% ================= Services og repositories =================
  class ICurrentUser {
    <<interface>>
    +Identity: UserIdentity
  }
  class CurrentMember {
    -currentUser: ICurrentUser
    -organizations: IOrganizationRepository
    +FindOrganizationAsync() Task~Organization?~
    +RequireAsync() Task~(Organization, User)~
    +Reset()
  }
  class IActivityLogger {
    <<interface>>
    +LogAsync(action: ActivityAction, subjectId: Guid?) Task
    +LogAsync(action: ActivityAction, subjectId: Guid?, details: string?) Task
    +LogAsync(organizationId: Guid, userId: Guid, action: ActivityAction, subjectId: Guid?) Task
  }
  class ActivityLogger {
    -log: IActivityLogRepository
    -member: CurrentMember
    -clock: TimeProvider
  }
  class OrganizationService {
    -organizations: IOrganizationRepository
    -currentUser: ICurrentUser
    -member: CurrentMember
    -log: IActivityLogger
    -unitOfWork: IUnitOfWork
    +CreateAsync(name: string, cvr: string, sector: Sector?, size: OrganizationSize?) Task~Organization~
  }
  class UserActivityService {
    -organizations: IOrganizationRepository
    -member: CurrentMember
    -log: IActivityLogger
    -unitOfWork: IUnitOfWork
    +RecordSignInAsync(externalId: string) Task
    +RecordSignOutAsync() Task
  }
  class FrameworkService {
    -frameworks: IFrameworkRepository
    -projects: IProjectRepository
    -extractor: IRequirementExtractor
    -member: CurrentMember
    -log: IActivityLogger
    -unitOfWork: IUnitOfWork
    -clock: TimeProvider
    +AddAsync(name: string, fileName: string, content: byte[]) Task~Framework~
    +UploadVersionAsync(frameworkId: Guid, fileName: string, content: byte[]) Task~FrameworkVersion~
    +AddRequirementAsync(frameworkVersionId: Guid, code: string, title: string, description: string?) Task
    +ChangeRequirementAsync(frameworkVersionId: Guid, requirementId: Guid, code: string, title: string, description: string?) Task
    +RemoveRequirementAsync(frameworkVersionId: Guid, requirementId: Guid) Task
    +SetAppliesFromAsync(frameworkVersionId: Guid, appliesFrom: DateOnly?) Task
    +ActivateAsync(frameworkVersionId: Guid) Task
    +EnableBuiltInAsync(frameworkId: Guid) Task
    +DisableBuiltInAsync(frameworkId: Guid) Task
  }
  class OrganizationQueries {
    -member: CurrentMember
    +MineAsync() Task~Organization?~
    +GetAsync(id: Guid) Task~Organization?~
  }
  class FrameworkQueries {
    -frameworks: IFrameworkRepository
    -member: CurrentMember
    +ListAsync() Task~IReadOnlyList~Framework~~
    +GetOwnAsync(frameworkId: Guid) Task~Framework?~
    +GetVersionAsync(frameworkVersionId: Guid) Task
    +GetDocumentAsync(frameworkVersionId: Guid) Task
    +BuiltInAsync() Task
  }
  class ProjectQueries {
    -projects: IProjectRepository
    -log: IActivityLogRepository
    -member: CurrentMember
    +ListAsync() Task~IReadOnlyList~Project~~
    +GetAsync(projectId: Guid) Task~Project?~
    +ActivityAsync(projectId: Guid) Task~IReadOnlyList~ActivityLogEntry~~
  }
  class IRequirementExtractor {
    <<interface>>
    +Extract(pdf: byte[]) IReadOnlyList~ExtractedRequirement~
  }
  class PdfRequirementExtractor
  class IFrameworkRepository {
    <<interface>>
    +NameExistsAsync(organizationId: Guid, name: string) Task~bool~
    +AddAsync(framework: Framework) Task
    +AddDocumentAsync(frameworkVersionId: Guid, content: byte[]) Task
    +GetAsync(organizationId: Guid, frameworkId: Guid) Task~Framework?~
    +GetByVersionWithRequirementsAsync(organizationId: Guid, frameworkVersionId: Guid) Task~Framework?~
    +ListAsync(organizationId: Guid) Task~IReadOnlyList~Framework~~
    +GetAvailableAsync(organizationId: Guid, frameworkId: Guid) Task~Framework?~
    +GetDocumentAsync(organizationId: Guid, frameworkVersionId: Guid) Task
    +ListBuiltInAsync() Task~IReadOnlyList~Framework~~
    +GetBuiltInAsync(frameworkId: Guid) Task~Framework?~
    +GetActiveSelectionAsync(organizationId: Guid, frameworkVersionId: Guid) Task~OrganizationFramework?~
    +AddSelectionAsync(selection: OrganizationFramework) Task
  }
  class ProjectService {
    -projects: IProjectRepository
    -frameworks: IFrameworkRepository
    -member: CurrentMember
    -log: IActivityLogger
    -unitOfWork: IUnitOfWork
    -clock: TimeProvider
    -carryOver: VersionCarryOver
    +CreateAsync(name: string, description: string?, intendedPurpose: string, scope: string?, phase: LifecyclePhase, frameworkIds: Guid[]?) Task~Project~
    +AddFrameworkAsync(projectId: Guid, frameworkId: Guid, frameworkVersionId: Guid?) Task
    +UseNewestVersionAsync(projectId: Guid, frameworkId: Guid) Task
    +RemoveFrameworkAsync(projectId: Guid, frameworkId: Guid) Task
    +UpdateAsync(projectId: Guid, name: string, description: string?, intendedPurpose: string, scope: string?) Task
    +ChangePhaseAsync(projectId: Guid, phase: LifecyclePhase, supportEndsOn: DateOnly?, supportReason: string?) Task
    +SetSupportPeriodAsync(projectId: Guid, endsOn: DateOnly, reason: string?) Task
    +ChangeRequirementMethodsAsync(projectId: Guid, methods: RequirementMethods) Task
  }
  class IProjectRepository {
    <<interface>>
    +NameExistsAsync(organizationId: Guid, name: string, exceptProjectId: Guid?) Task~bool~
    +AddAsync(project: Project) Task
    +GetAsync(organizationId: Guid, projectId: Guid) Task~Project?~
    +ListAsync(organizationId: Guid) Task~IReadOnlyList~Project~~
    +ListUsingFrameworkAsync(organizationId: Guid, frameworkId: Guid) Task~IReadOnlyList~Project~~
  }
  class IOrganizationRepository {
    <<interface>>
    +CvrExistsAsync(cvr: string) Task~bool~
    +AddAsync(organization: Organization) Task
    +GetByIdAsync(id: Guid) Task~Organization?~
    +GetByMemberAsync(externalId: string) Task~Organization?~
  }
  class IActivityLogRepository {
    <<interface>>
    +AppendAsync(entry: ActivityLogEntry) Task
    +ListAboutAsync(organizationId: Guid, subjectId: Guid) Task~IReadOnlyList~ActivityLogEntry~~
    +ListInOrderWrittenAsync(organizationId: Guid) Task~IReadOnlyList~ActivityLogEntry~~
  }
  class IUnitOfWork {
    <<interface>>
    +SaveChangesAsync() Task
  }
  ProjectService --> VersionCarryOver
  ProjectService --> PhaseGates : before a phase change
  ProjectService --> ISecurityEventRepository : end of support
  CurrentMember --> ICurrentUser : currentUser
  CurrentMember --> IOrganizationRepository : organizations
  ActivityLogger ..|> IActivityLogger
  ActivityLogger --> IActivityLogRepository : log
  ActivityLogger --> CurrentMember : member
  OrganizationService --> IOrganizationRepository : organizations
  OrganizationService --> ICurrentUser : currentUser
  OrganizationService --> CurrentMember : member
  OrganizationService --> IActivityLogger : log
  OrganizationService --> IUnitOfWork : unitOfWork
  UserActivityService --> IOrganizationRepository : organizations
  UserActivityService --> CurrentMember : member
  UserActivityService --> IActivityLogger : log
  UserActivityService --> IUnitOfWork : unitOfWork
  FrameworkService --> IFrameworkRepository : frameworks
  FrameworkService --> IRequirementExtractor : extractor
  PdfRequirementExtractor ..|> IRequirementExtractor
  FrameworkService --> CurrentMember : member
  FrameworkService --> IActivityLogger : log
  FrameworkService --> IUnitOfWork : unitOfWork
  OrganizationQueries --> CurrentMember : member
  FrameworkQueries --> IFrameworkRepository : frameworks
  FrameworkQueries --> CurrentMember : member
  ProjectQueries --> IProjectRepository : projects
  ProjectQueries --> CurrentMember : member
  FrameworkService ..> CatalogFile : validerer
  ProjectService --> IProjectRepository : projects
  ProjectService --> CurrentMember : member
  ProjectService --> IActivityLogger : log
  ProjectService --> IUnitOfWork : unitOfWork
  ProjectService ..> Project : opretter
  IProjectRepository ..> Project
  ProjectService --> IFrameworkRepository : frameworks
  FrameworkService --> IProjectRepository : projects
  IFrameworkRepository ..> Framework
  IFrameworkRepository ..> OrganizationFramework
  OrganizationService ..> Organization : opretter
  IOrganizationRepository ..> Organization
  IActivityLogRepository ..> ActivityLogEntry
  %% ================= AI-adaptere (B29, B36) =================
  OllamaEmbeddingModel ..|> IEmbeddingModel
  OpenAiCompatibleEmbeddingModel ..|> IEmbeddingModel
  OllamaRationaleWriter ..|> IRationaleWriter
  OpenAiCompatibleRationaleWriter ..|> IRationaleWriter
```

### Projekt, frameworks, krav og evidens

```mermaid
classDiagram
  direction TB
  %% ================= Projekt =================
  class Project {
    -excludedFromAiSharing: bool
    -id: Guid
    -version: uint
    -organizationId: Guid
    -name: string
    -description: string
    -intendedPurpose: string
    -scope: string
    -phase: LifecyclePhase
    -kind: ProjectKind
    -requirementMethods: RequirementMethods
    -supportEndsOn: DateOnly?
    -supportPeriodReason: string?
    -releasedOn: DateOnly?
    -endOfSupportOn: DateOnly?
    -lastPlacedOnMarketOn: DateOnly?
    -retainUntil: DateOnly?
    -workItems: List~WorkItem~
    -frameworks: List~ProjectFramework~
    +Frameworks: IEnumerable~ProjectFramework~
    +IsClosed: bool
    +Create(organizationId: Guid, name: string, description: string?, intendedPurpose: string, scope: string?, phase: LifecyclePhase)$ Project
    +FrameworkInUse(frameworkId: Guid) ProjectFramework?
    +UseFramework(framework: Framework, version: FrameworkVersion, userId: Guid, at: DateTime) ProjectFramework
    +ChangeFrameworkVersion(framework: Framework, version: FrameworkVersion, userId: Guid, at: DateTime) bool
    +RemoveFramework(framework: Framework, userId: Guid, at: DateTime)
    +Update(name: string, description: string?, intendedPurpose: string, scope: string?) IReadOnlyList~ProjectChange~
    +ChangePhase(phase: LifecyclePhase, today: DateOnly?) ProjectChange?
    +SetSupportPeriod(endsOn: DateOnly, reason: string?, today: DateOnly) ProjectChange?
    +ChangeRequirementMethods(methods: RequirementMethods) ProjectChange?
    +EndSupport(lastPlacedOnMarket: DateOnly, keepUntil: DateOnly?, today: DateOnly) ProjectChange
    +EnsureMayBeRemoved(today: DateOnly)
    -vulnerabilityContactEmail: string?
    +SetVulnerabilityContact(email: string?, defaultContact: VulnerabilityContact) ProjectChange?
    -archivedAt: DateTime?
    -archivedById: Guid?
    +Archive(userId: Guid, at: DateTime)
    +Restore()
  }
  class VulnerabilityContact {
    <<record>>
    +Email: string?
    +Source: string
    +For(project: Project, members: User[])$ VulnerabilityContact
    +Default(members: User[])$ VulnerabilityContact
  }
  Project ..> VulnerabilityContact : US-103
  class ProjectChange {
    <<record>>
    +Field: string
    +OldValue: string
    +NewValue: string
  }
  Project --> ProjectKind
  Project --> RequirementMethods
  Project "1" --> "0..*" Scan
  Project "1" --> "0..*" Finding
  Project "1" -- "*" ProjectClassification : history
  Project "1" --> "*" ProjectFramework : frameworks
  Project ..> ProjectChange : returns
  Project "1" --> "*" WorkItem : workItems
  Project "1" *-- "0..1" GitHubLink : gitHub
  Project "1" --> "*" RequirementDocument : requirement specifications
  Project "1" --> "*" Risk : risks
  %% ================= Livsfasernes tjeklister =================
  class ChecklistItem {
    <<record>>
    +Key: string
    +Phase: LifecyclePhase
    +Regulation: string
    +Reference: string
    +Text: string
    +Check: ChecklistCheck
  }
  class ProjectChecklistEntry {
    -id: Guid
    -projectId: Guid
    -itemKey: string
    -done: bool
    -doneById: Guid?
    -doneRole: UserRole?
    -doneAt: DateTime?
    -comment: string?
    -evidenceUrl: string?
    -turnedOff: bool
    -offReason: string?
    -turnedOn: bool
    -changedAt: DateTime
    +For(projectId, itemKey, at)$ ProjectChecklistEntry
    +Tick(userId, role, comment, evidenceUrl, at)
    +Untick(at: DateTime)
    +TurnOff(reason: string, at: DateTime)
    +TurnOn(at: DateTime)
  }
  class OrganisationChecklistItem {
    -id: Guid
    -organizationId: Guid
    -phase: LifecyclePhase
    -text: string
    -frameworkId: Guid?
    -source: string
    -reference: string
    -createdAt: DateTime
    -removedAt: DateTime?
    +IsActive: bool
    +Key: string
    +Create(organizationId, phase, text, frameworkId, source, reference, at)$ OrganisationChecklistItem
    +Change(text: string, reference: string)
    +Remove(at: DateTime)
    +AsItem() ChecklistItem
    +AppliesTo(project: Project) bool
  }
  class ChecklistState {
    <<enumeration>>
    Done
    Missing
    TurnedOff
    NotChosen
  }
  ProjectChecklistEntry "*" --> "1" Project
  ProjectChecklistEntry ..> ChecklistItem : itemKey
  OrganisationChecklistItem "*" --> "1" Organization
  OrganisationChecklistItem ..> ChecklistItem : as item
  %% ================= Frameworks og krav =================
  class Framework {
    -id: Guid
    -ownerOrganizationId: Guid?
    -name: string
    -scope: FrameworkScope
    -level: FrameworkLevel
    -implementsFrameworkId: Guid?
    -country: string?
    -tableColumns: string?
    -versions: List~FrameworkVersion~
    +LatestVersion: FrameworkVersion
    +CurrentVersion(today: DateOnly) FrameworkVersion?
    +UpcomingVersion(today: DateOnly) FrameworkVersion?
    +IsBuiltIn: bool
    +RequireCurrentVersion(today: DateOnly) FrameworkVersion
    +Version(versionId: Guid) FrameworkVersion
    +Create(organizationId: Guid, name: string, file: CatalogFile, uploadedById: Guid, uploadedAt: DateTime)$ Framework
    +AddVersion(file: CatalogFile, uploadedById: Guid, uploadedAt: DateTime) FrameworkVersion
    +RememberColumns(columns: string?)
  }
  class FrameworkVersion {
    -id: Guid
    -frameworkId: Guid
    -number: int
    -fileName: string
    -sizeInBytes: long
    -sha256: string
    -uploadedById: Guid?
    -uploadedAt: DateTime
    -source: CatalogSource
    -sourceReference: string?
    -status: FrameworkVersionStatus
    -activatedAt: DateTime?
    -activatedById: Guid?
    -appliesFrom: DateOnly?
    -extraction: ExtractionCheck?
    -requirements: List~Requirement~
    +IsActive: bool
    +AppliesOn(today: DateOnly) bool
    +IsUpcomingOn(today: DateOnly) bool
    +SetAppliesFrom(appliesFrom: DateOnly?)
    +AddRequirement(code: string, title: string, description: string?) Requirement
    +ChangeRequirement(requirementId: Guid, code: string, title: string, description: string?)
    +RemoveRequirement(requirementId: Guid)
    +Activate(userId: Guid, at: DateTime)
  }
  class CatalogFile {
    <<value object>>
    +FileName: string
    +Content: byte[]
    +Sha256: string
    +Format: CatalogFormat
    +Create(fileName: string, content: byte[])$ CatalogFile
    +FormatOf(fileName: string)$ CatalogFormat?
  }
  class CatalogFormat {
    <<enumeration>>
    Pdf
    Word
    Excel
    Csv
    Html
    Formex
  }
  class CompletenessCheck {
    <<value object>>
    +Source: string
    +Articles: int
    +Annexes: int
    +Paragraphs: int
    +Points: int
    +Requirements: int
    +LeftOut: List~LeftOutPart~
    +Profile: string?
    +Groups: List~CompletenessGroup~
    +HasGaps: bool
    +Summary: string
  }
  class LeftOutPart {
    <<value object>>
    +Code: string
    +Reason: string
  }
  class CompletenessGroup {
    <<value object>>
    +Name: string
    +Expected: int
    +Found: int
    +Missing: List~string~
    +Extra: List~string~
  }
  CompletenessCheck *-- LeftOutPart
  CompletenessCheck *-- CompletenessGroup
  FrameworkVersion --> CompletenessCheck : completeness
  class RequirementKind {
    <<enumeration>>
    Requirement
    Recommendation
    Characteristic
  }
  class Requirement {
    -id: Guid
    -version: uint
    -frameworkVersionId: Guid
    -code: string
    -title: string
    -description: string
    -position: int
    -group: string?
    -reference: string?
    -implements: string?
    -parentId: Guid?
    -kind: RequirementKind
    -texts: List~RequirementText~
    +IsRecommendation: bool
    +HasSameTextAs(other: Requirement) bool
    +Show(language: string?) (string, string, bool)
  }
  Requirement --> Requirement : sits under
  Requirement --> RequirementKind
  CatalogFile --> CatalogFormat
  class RequirementText {
    -id: Guid
    -requirementId: Guid
    -language: string
    -title: string
    -description: string
  }
  class FrameworkLevel {
    <<enumeration>>
    Product
    Organisation
  }
  class ProjectKind {
    <<enumeration>>
    Product
    Organisation
  }
  class Nis2Assessment {
    -id: Guid
    -organizationId: Guid
    -sector: Sector
    -service: Nis2Service
    -employees: int
    -turnoverMillions: decimal
    -balanceSheetMillions: decimal
    -designatedByAuthority: bool
    -result: Nis2Result
    -reason: string
    -uses2024_2690: bool
    -assessedById: Guid
    -assessedAt: DateTime
    +Assess(...)$ Nis2Assessment
    +SizeOf(employees: int, turnover: decimal, balance: decimal)$ OrganizationSize
  }
  Requirement "1" *-- "0..*" RequirementText : texts
  Framework "0..*" --> "0..1" Framework : implements
  Framework --> FrameworkLevel
  class DocumentLinkSuggestion {
    -id: Guid
    -organizationId: Guid
    -documentId: Guid
    -frameworkId: Guid
    -requirementCode: string
    -score: double
    -rank: int
    -embeddingModel: string
    -promptVersion: string
    -status: SuggestionStatus
    +Approve(userId: Guid, at: DateTime, role: UserRole?)
    +Reject(reason: RejectionReason?, comment: string?, userId: Guid, at: DateTime, role: UserRole?)
    +Replace()
  }
  DocumentSuggestionService ..> DocumentLinkSuggestion : opretter
  OrganisationAreaService ..> Project : organisation area
  OrganisationAreaService ..> Nis2Assessment : opretter
  RequirementApplicability --> Risk : justified by
  class GapDismissal {
    -id: Guid
    -projectId: Guid
    -key: string
    -stamp: string
    -reason: string
    -dismissedById: Guid
    -dismissedAt: DateTime
    +Hides(key, stamp) bool
  }
  GapDismissal --> Project
  class StoryDraft {
    -id: Guid
    -projectId: Guid
    -requirementId: Guid
    -title: string
    -role: string
    -story: string
    -rules: string
    -examples: string
    -form: DraftForm
    -alsoCovers: Guid[]
    -fits: string?
    -postconditions: string
    -fromGaps: bool
    +ForGaps(projectId, form, covers, title, role, story, rules, examples, postconditions, fits, model, promptVersion, at)$ StoryDraft
    +CopyText(codes) string
    -model: string
    -promptVersion: string
    -status: StoryDraftStatus
    -editedByPerson: bool
    -workItemId: Guid?
    +Accept(title, role, story, rules, examples, userId, at, role)
    +Discard(reason, userId, at, role)
    +LinkedTo(workItemId)
    +IssueBody(requirementCode) string
  }
  StoryDraft --> Requirement : drafted for
  class RiskMeasureSuggestion {
    -id: Guid
    -riskId: Guid
    -requirementId: Guid?
    -workItemId: Guid?
    -score: double
    -status: SuggestionStatus
    +Approve(userId, at, role)
    +Reject(reason, comment, userId, at, role)
  }
  RiskMeasureSuggestion --> Risk
  class EvidenceStoryLink {
    -id: Guid
    -projectId: Guid
    -evidenceId: Guid
    -workItemId: Guid
    -source: LinkSource
    -linkedById: Guid
    -linkedAt: DateTime
    -removedAt: DateTime?
    +Remove(userId, at)
  }
  class EvidenceStorySuggestion {
    -id: Guid
    -evidenceId: Guid
    -workItemId: Guid
    -score: double
    -rank: int
    -status: SuggestionStatus
    +Approve(userId, at, role)
    +Reject(reason, comment, userId, at, role)
  }
  EvidenceStoryLink --> Evidence : shows done
  EvidenceStoryLink --> WorkItem : story
  EvidenceStorySuggestion --> Evidence
  EvidenceStorySuggestion --> WorkItem
  class EvidenceKind {
    <<enumeration>>
    Proof
    Documentation
  }
  class DocumentationDecision {
    -id: Guid
    -organizationId: Guid
    -requirementId: Guid
    -enough: bool
    -reason: string
    -decidedById: Guid
    -decidedRole: UserRole?
    -decidedAt: DateTime
    +Decide(organizationId, requirementId, enough, reason, userId, role, at)$ DocumentationDecision
  }
  DocumentationDecision --> Requirement : documentation is enough for
  class PassageCheck {
    <<value object>>
    +Verdict: PassageVerdict
    +Passage: string
    +Missing: string?
    +Model: string
  }
  class PassageVerdict {
    <<enumeration>>
    Meets
    Partly
  }
  PassageCheck --> PassageVerdict
  DocumentLinkSuggestion ..> PassageCheck : checked
  class RequirementScopeDecision {
    -id: Guid
    -organizationId: Guid
    -requirementId: Guid
    -scope: RequirementScope
    -reason: string
    -decidedById: Guid
    -decidedRole: UserRole?
    -decidedAt: DateTime
    +Decide(organizationId, requirementId, scope, reason, userId, role, at)$ RequirementScopeDecision
  }
  class RequirementScope {
    <<enumeration>>
    OrganisationWide
    CarriedOutInProjects
  }
  RequirementScopeDecision --> RequirementScope : scope
  RequirementScopeDecision --> Requirement : where it is met
  class DefinitionOfDone {
    -id: Guid
    -projectId: Guid
    -version: int
    -userStoryCriteria: string
    -useCaseCriteria: string
    -requirementCriteria: string
    +Default(projectId)$ DefinitionOfDone
    +For(kind: WorkItemType) List~DoneCriterion~
    +Change(kind, checks, manual, userId, role, at)
  }
  class DoneTick {
    -id: Guid
    -workItemId: Guid
    -criterion: string
    -tickedById: Guid
    -tickedAt: DateTime
    -untickedAt: DateTime?
    +CountsFor(item: WorkItem) bool
  }
  DefinitionOfDone --> Project : for
  DoneTick --> WorkItem : on
  class DraftForm {
    <<enumeration>>
    UserStory
    UseCase
    Requirement
  }
  StoryDraft --> DraftForm : form
  class RequirementApplicability {
    -id: Guid
    -projectId: Guid
    -requirementId: Guid
    -reason: string
    -riskId: Guid?
    -decidedById: Guid
    -decidedAt: DateTime
    -revokedById: Guid?
    -revokedAt: DateTime?
    -needsReview: bool
    -carriedFromRequirementId: Guid?
    -reviewedById: Guid?
    -reviewedAt: DateTime?
    +IsActive: bool
    +NotApplicable(projectId: Guid, requirementId: Guid, reason: string, userId: Guid, at: DateTime)$ RequirementApplicability
    +CarryTo(requirementId: Guid, textChanged: bool) RequirementApplicability
    +MarkReviewed(userId: Guid, at: DateTime)
    +Revoke(userId: Guid, at: DateTime)
  }
  class OrganizationFramework {
    -id: Guid
    -organizationId: Guid
    -frameworkVersionId: Guid
    -enabledAt: DateTime
    -enabledById: Guid
    -disabledAt: DateTime?
    -disabledById: Guid?
    +IsActive: bool
    +Enable(organizationId: Guid, frameworkVersionId: Guid, enabledById: Guid, enabledAt: DateTime)$ OrganizationFramework
    +Disable(disabledById: Guid, disabledAt: DateTime)
  }
  class RequirementMethods {
    <<enumeration>>
    GitHubUserStories
    RequirementSpecification
    UseCases
  }
  class ProjectFramework {
    -id: Guid
    -projectId: Guid
    -frameworkId: Guid
    -frameworkVersionId: Guid
    -addedAt: DateTime
    -addedById: Guid
    -removedAt: DateTime?
    -removedById: Guid?
    +IsActive: bool
  }
  Framework "*" --> "0..1" Organization : owner
  OrganizationFramework "*" --> "1" FrameworkVersion
  ProjectFramework "*" --> "1" FrameworkVersion
  Framework "1" --> "*" FrameworkVersion : versions
  FrameworkVersion "1" --> "*" Requirement : requirements
  RequirementApplicability "*" --> "1" Requirement
  RequirementApplicability "*" --> "1" Project
  Framework ..> CatalogFile
  note for FrameworkVersion "BuiltIn: ownerOrganizationId = null / Imported: ownerOrganizationId påkrævet"
  %% ================= Evidens =================
  Evidence --> EvidenceKind : kind
  class Evidence {
    -id: Guid
    -projectId: Guid
    -title: string
    -url: string?
    -fileName: string?
    -contentType: string?
    -sizeInBytes: long?
    -sha256: string?
    -validUntil: DateOnly?
    -addedById: Guid
    -addedRole: UserRole?
    -addedAt: DateTime
    -removedById: Guid?
    -removedAt: DateTime?
    -chosenKind: EvidenceKind?
    -kindChangedById: Guid?
    -kindChangedAt: DateTime?
    +IsActive: bool
    +IsFile: bool
    +Kind: EvidenceKind
    +ChangeKind(kind: EvidenceKind, userId: Guid, at: DateTime) bool
    +ForLink(projectId, requirementId, title, url, validUntil, addedById, role, at)$ Evidence
    +ForFile(projectId, requirementId, title, file: EvidenceFile, validUntil, addedById, role, at)$ Evidence
    +CarryTo(requirementId: Guid) Evidence
    +IsExpiredOn(today: DateOnly) bool
    +Remove(userId: Guid, at: DateTime)
    +WasRemovedWith(link: EvidenceLink) bool
    +Restore()
  }
  class EvidenceFile {
    <<value object>>
    +FileName: string
    +ContentType: string
    +Content: byte[]
    +Sha256: string
    +Create(fileName: string, content: byte[])$ EvidenceFile
  }
  Evidence "1" -- "*" EvidenceLink
  Evidence "1" -- "*" EvidenceLinkSuggestion
  Evidence --> OrganisationDocument : from
  Evidence ..> DiagramContent : read when added
  Evidence "*" --> "1" Project
  Evidence "*" --> "1" Requirement
  Evidence ..> EvidenceFile : made from
  %% ================= Testresultater =================
  class TestRunUpload {
    -id: Guid
    -projectId: Guid
    -fileName: string
    -sha256: string
    -uploadedById: Guid
    -uploadedAt: DateTime
    -passed: int
    -failed: int
    -suggested: int
    -blocked: int
    -alreadySuggested: int
    -unknownTags: string
    -otherFrameworks: string
    -whyNothing: string?
  }
  TestRunUpload "*" --> "1" Project
  class Withdrawal {
    <<static>>
    +Reason(reason: string)$ string
  }
```

### Arbejdselementer, AI og feedback

```mermaid
classDiagram
  direction TB
  %% ================= Arbejdselementer og AI =================
  EvidenceLinkSuggestion ..> PassageCheck : checked
  class WorkItem {
    -id: Guid
    -projectId: Guid
    -type: WorkItemType
    -source: WorkItemSource
    -externalReference: string
    -url: string
    -title: string
    -rules: string
    -examples: string
    -gherkin: string
    -description: string
    -acceptanceCriteria: string
    -useCase: UseCaseSections?
    -labels: string
    -state: WorkItemState
    -documentId: Guid?
    -documentVersion: int?
    -removedInVersion: int?
    -firstSyncedAt: DateTime
    -lastSyncedAt: DateTime
    +Create(projectId: Guid, source: WorkItemSource, item: ExternalWorkItem, at: DateTime)$ WorkItem
    +FromDocument(projectId: Guid, documentId: Guid, type: WorkItemType, item: DocumentWorkItem, version: int, at: DateTime)$ WorkItem
    +Update(item: ExternalWorkItem, at: DateTime) bool
    +UpdateFromDocument(item: DocumentWorkItem, version: int, at: DateTime) bool
    +MarkRemoved() bool
    +MarkRemovedIn(version: int) bool
  }
  class RequirementDocument {
    -id: Guid
    -projectId: Guid
    -name: string
    -createdAt: DateTime
    -kind: DocumentKind
    -idPattern: string?
    -versions: List~RequirementDocumentVersion~
    +NextVersionNumber: int
    +Create(projectId: Guid, name: string, at: DateTime)$ RequirementDocument
    +AddVersion(file: RequirementFile, counts: ImportCounts, skipped: string[], userId: Guid, at: DateTime, idPattern: IdPattern?) RequirementDocumentVersion
  }
  class UseCaseSections {
    <<value object>>
    -primaryActor: string
    -preconditions: string
    -steps: List~string~
    -extensions: string
    -postconditions: string
    +AcceptanceCriteria: string
  }
  class DocumentKind {
    <<enumeration>>
    RequirementSpecification
    UseCases
  }
  class IdPattern {
    <<value object>>
    +Default: string$
    -value: string
    +Create(value: string?)$ IdPattern
    +MatchStart(text: string) (string, string)?
  }
  class RequirementDocumentVersion {
    -id: Guid
    -number: int
    -fileName: string
    -contentType: string
    -sha256: string
    -uploadedById: Guid
    -uploadedAt: DateTime
    -added: int
    -changed: int
    -removed: int
    -skippedRows: List~string~
    +Summary: string
  }
  class IRequirementDocumentReaderFactory {
    <<interface>>
    +Supported: (string, DocumentKind)[]
    +For(extension: string, kind: DocumentKind) IRequirementDocumentReader?
  }
  class IRequirementDocumentReader {
    <<interface>>
    +Extension: string
    +Kind: DocumentKind
    +UsesIdPattern: bool
    +Read(content: byte[], idPattern: IdPattern) RequirementReadResult
  }
  class RequirementDocumentService {
    +UploadAsync(projectId: Guid, fileName: string, content: byte[], documentId: Guid?, idPattern: string?, kind: DocumentKind) Task~RequirementDocumentVersion~
  }
  class GitHubLink {
    <<owned by Project>>
    -repository: string
    -label: string
    -connectedAt: DateTime
    -connectedById: Guid
    -lastSyncedAt: DateTime?
    -lastSyncError: string?
    -skipped: List~SkippedIssue~
    -encryptedToken: string?
    -tokenChangedAt: DateTime?
    +HasToken: bool
    +SetToken(encryptedToken: string, at: DateTime)
    +RemoveToken(at: DateTime) bool
    +RecordSuccess(at: DateTime, skipped: SkippedIssue[])
    +RecordFailure(message: string)
  }
  class GitHubAddress {
    +Kind: GitHubAddressKind
    +Owner: string
    +Repository: string?
    +ProjectNumber: int?
    +Parse(address: string)$ GitHubAddress
  }
  class IGitHubProjects {
    <<interface>>
    +ListAsync(organization: string, token: string) Task
  }
  IGitHubProjects <|.. GitHubWorkItemSource
  class IWorkItemSource {
    <<interface>>
    +Source: WorkItemSource
    +ReadAsync(query: WorkItemQuery) Task~WorkItemReadResult~
  }
  class GitHubWorkItemSource
  class WorkItemSyncService {
    -projects: IProjectRepository
    -workItems: IWorkItemRepository
    -github: IWorkItemSource
    -notifier: IWorkItemNotifier
    -member: CurrentMember
    -log: IActivityLogger
    -secrets: ISecretProtector
    +LinkGitHubAsync(projectId: Guid, repository: string, label: string?) Task
    +SetGitHubTokenAsync(projectId: Guid, token: string) Task
    +RemoveGitHubTokenAsync(projectId: Guid) Task
    +SyncNowAsync(projectId: Guid) Task~SyncResult~
    +SyncAllAsync() Task
  }
  class ISecretProtector {
    <<interface>>
    +Protect(secret: string) string
    +Unprotect(protectedSecret: string) string
  }
  class DataProtectionSecretProtector
  class IWorkItemNotifier {
    <<interface>>
    +WorkItemsChangedAsync(projectId: Guid) Task
  }
  class EvidenceLink {
    -id: Guid
    -projectId: Guid
    -evidenceId: Guid
    -requirementId: Guid
    -source: LinkSource
    -linkedById: Guid
    -linkedRole: UserRole?
    -linkedAt: DateTime
    -removedById: Guid?
    -removedAt: DateTime?
    -needsReview: bool
    -carriedFromRequirementId: Guid?
    -reviewedById: Guid?
    -reviewedAt: DateTime?
    +Create(projectId, evidenceId, requirementId, linkedById, role, at, source)$ EvidenceLink
    +CarryTo(requirementId: Guid, textChanged: bool) EvidenceLink
    +MarkReviewed(userId: Guid, at: DateTime)
    +Remove(userId: Guid, at: DateTime)
  }
  class EvidenceLinkSuggestion {
    -id: Guid
    -projectId: Guid
    -evidenceId: Guid
    -requirementId: Guid
    -score: double
    -rank: int
    -rationale: string?
    -embeddingModel: string
    -promptVersion: string
    -status: SuggestionStatus
    +Approve(userId: Guid, at: DateTime, role: UserRole?)
    +Reject(reason: RejectionReason?, comment: string?, userId: Guid, at: DateTime, role: UserRole?)
  }
  class EvidenceSuggestion {
    -id: Guid
    -projectId: Guid
    -requirementId: Guid
    -source: EvidenceSourceKind
    -title: string
    -url: string?
    -externalId: string
    -passingCount: int
    -failingCount: int
    -status: EvidenceSuggestionStatus
    -evidenceId: Guid?
    +FromTestRun(...)$ EvidenceSuggestion
    +FromPullRequest(...)$ EvidenceSuggestion
    +Accept(evidenceId: Guid, userId: Guid, role: UserRole?, at: DateTime)
    +Reject(reason: string, userId: Guid, role: UserRole?, at: DateTime)
  }
  class EvidenceSuggestionService {
    +UploadTestResultsAsync(projectId: Guid, fileName: string, content: byte[]) Task~TestRunResult~
    +SuggestFromPullRequestsAsync(project: Project, token: string?) Task~int~
    +AcceptAsync(projectId: Guid, suggestionId: Guid) Task
    +RejectAsync(projectId: Guid, suggestionId: Guid, reason: string) Task
  }
  class ITestResultsReader {
    <<interface>>
    +Read(content: byte[]) TestCaseResult[]
  }
  class IPullRequestReader {
    <<interface>>
    +ClosingPullRequestsAsync(repository: string, issueNumber: int, token: string?) Task
  }
  EvidenceSuggestionService --> ITestResultsReader
  EvidenceSuggestionService --> IPullRequestReader
  EvidenceSuggestion ..> Evidence : becomes
  WorkItemSyncService --> EvidenceSuggestionService
  class EvidenceService {
    +AddAsync(projectId, title, url, fileName, content, validUntil) Task~EvidenceAdded~
    +LinkAsync(projectId: Guid, evidenceId: Guid, requirementIds: Guid[]) Task
    +UnlinkAsync(projectId: Guid, linkId: Guid) Task
    +RemoveAsync(projectId: Guid, evidenceId: Guid) Task
    +ShowMoreAsync(projectId: Guid, evidenceId: Guid) Task~int~
    +ApproveAsync(projectId: Guid, suggestionId: Guid) Task
    +RejectAsync(projectId: Guid, suggestionId: Guid, reason: RejectionReason?, comment: string?) Task
  }
  class EvidenceQueries {
    +ForProjectAsync(projectId: Guid) Task~EvidenceTab?~
  }
  class IEvidenceTextReader {
    <<interface>>
    +Read(contentType: string, content: byte[]) string?
  }
  EvidenceService --> IEvidenceTextReader
  EvidenceService --> IEmbeddingModel
  class RequirementLink {
    -id: Guid
    -projectId: Guid
    -requirementId: Guid
    -workItemId: Guid
    -source: LinkSource
    -linkedById: Guid
    -linkedAt: DateTime
    -removedById: Guid?
    -removedAt: DateTime?
    -needsReview: bool
    -carriedFromRequirementId: Guid?
    -reviewedById: Guid?
    -reviewedAt: DateTime?
    +IsActive: bool
    +Create(projectId: Guid, requirementId: Guid, workItemId: Guid, linkedById: Guid, at: DateTime)$ RequirementLink
    +CarryTo(requirementId: Guid, textChanged: bool) RequirementLink
    +MarkReviewed(userId: Guid, at: DateTime)
    +Remove(userId: Guid, at: DateTime)
  }
  class VersionCarryOver {
    +CarryAsync(project: Project, frameworkId: Guid, fromVersionId: Guid, toVersionId: Guid) Task~CarriedOver~
  }
  VersionCarryOver ..> RequirementLink
  VersionCarryOver ..> RequirementApplicability
  VersionCarryOver ..> Evidence
  class ComplianceService {
    +LinkAsync(projectId: Guid, requirementId: Guid, workItemId: Guid) Task
    +UnlinkAsync(projectId: Guid, linkId: Guid) Task
    +MarkNotApplicableAsync(projectId: Guid, requirementId: Guid, reason: string) Task
    +MarkApplicableAsync(projectId: Guid, requirementId: Guid) Task
    +ConfirmReviewAsync(projectId: Guid, requirementId: Guid) Task
    +AddEvidenceLinkAsync(projectId: Guid, requirementId: Guid, title: string, url: string, validUntil: DateOnly?) Task
    +AddEvidenceFileAsync(projectId: Guid, requirementId: Guid, title: string, fileName: string, content: byte[], validUntil: DateOnly?) Task
    +RemoveEvidenceAsync(projectId: Guid, evidenceId: Guid) Task
  }
  class ComplianceQueries {
    +ForProjectAsync(projectId: Guid) Task~ProjectCompliance?~
    +EvidenceFileAsync(projectId: Guid, evidenceId: Guid) Task
  }
  class ApplicabilitySuggestion {
    -id: Guid
    -projectId: Guid
    -frameworkId: Guid
    -requirementId: Guid
    -reason: string
    -contextUsed: string
    -classifiedAt: DateTime?
    -model: string
    -promptVersion: string
    -createdAt: DateTime
    -status: SuggestionStatus
    -decidedById: Guid?
    -decidedRole: UserRole?
    -decidedAt: DateTime?
    -argumentConfirmedAt: DateTime?
    -argumentConfirmedAt: DateTime?
    -argumentConfirmedAt: DateTime?
    +Create(projectId, frameworkId, requirementId, reason, contextUsed, classifiedAt, model, promptVersion, at)$ ApplicabilitySuggestion
    +Accept(userId: Guid, at: DateTime, role: UserRole?)
    +Reject(userId: Guid, at: DateTime, role: UserRole?)
    +Replace()
  }
  class AiContextBuilder {
    +ForAsync(project: Project, requirement: Requirement) Task~AiProjectContext~
  }
  class ApplicabilitySuggestionService {
    +SuggestAsync(projectId: Guid, frameworkId: Guid) Task~int~
    +AcceptAsync(projectId: Guid, suggestionId: Guid, reason: string?) Task
    +RejectAsync(projectId: Guid, suggestionId: Guid) Task
  }
  ApplicabilitySuggestionService --> AiContextBuilder
  ApplicabilitySuggestionService ..> ApplicabilitySuggestion
  class NeedsActionSuggestion {
    -id: Guid
    -projectId: Guid
    -frameworkId: Guid
    -requirementId: Guid
    -reason: string
    -priority: NeedsActionPriority
    -raisedByRisk: bool
    -contextUsed: string
    -model: string
    -promptVersion: string
    -createdAt: DateTime
    -status: NeedsActionStatus
    -decidedById: Guid?
    -decidedRole: UserRole?
    -decidedAt: DateTime?
    -decisionReason: string?
    +Create(projectId, frameworkId, requirementId, reason, priority, highRisk, contextUsed, model, promptVersion, at)$ NeedsActionSuggestion
    +Confirm(userId: Guid, at: DateTime, role: UserRole?)
    +Dismiss(reason: string, userId: Guid, at: DateTime, role: UserRole?)
    +Replace()
  }
  class NeedsActionService {
    +FindAsync(projectId: Guid, frameworkId: Guid) Task
    +CreateStoryAsync(projectId: Guid, markId: Guid) Task~AskResult~
    +DismissAsync(projectId: Guid, markId: Guid, reason: string?, riskId: Guid?) Task
  }
  class NeedsActionReassessment {
    -id: Guid
    -organizationId: Guid
    -projectId: Guid
    -reasons: string
    -requestedAt: DateTime
    -dueAt: DateTime
    -doneAt: DateTime?
    -waitingForAi: bool
    -result: string?
    +Request(organizationId, projectId, reason, at)$ NeedsActionReassessment
    +Again(reason: string, at: DateTime)
    +IsDue(now: DateTime) bool
    +WaitForAi()
    +Finish(result: string, at: DateTime)
  }
  NeedsActionService ..> NeedsActionReassessment
  NeedsActionService --> AiContextBuilder
  NeedsActionService ..> NeedsActionSuggestion
  NeedsActionService ..> ApplicabilitySuggestion
  RationaleService --> AiContextBuilder
  class MappingSuggestion {
    -id: Guid
    -projectId: Guid
    -workItemId: Guid
    -requirementId: Guid
    -score: double
    -rank: int
    -rationale: string?
    -embeddingModel: string
    -rationaleModel: string?
    -promptVersion: string
    -contextUsed: string?
    -createdAt: DateTime
    -status: SuggestionStatus
    -decidedById: Guid?
    -decidedAt: DateTime?
    -argumentConfirmedAt: DateTime?
    -rejectionReason: RejectionReason?
    -comment: string?
    +Approve(userId: Guid, at: DateTime)
    +Reject(reason: RejectionReason?, comment: string?, userId: Guid, at: DateTime)
    +Replace()
    +SetRationale(rationale: string, model: string, contextUsed: string?)
    -rejectedFingerprint: string?
    -earlierRejection: string?
    +JudgedOn(fingerprint: string)
    +StillRejects(currentFingerprint: string) bool
    +UndoRejection()
    +NoteEarlierRejection(note: string?)
  }
  class Fingerprint {
    <<static>>
    +Of(parts: string[]) string
    +Pair(item: string, requirement: string) string
    +WhatChanged(stored: string?, current: string) string?
  }
  class RejectionMemory {
    <<static>>
    +Of(requirement: Requirement) string
    +Note(rejected: string?, current: string, decidedBy: string, decidedAt: DateTime?, reason: RejectionReason?, item: string) string?
  }
  MappingSuggestion ..> Fingerprint : US-145
  RejectionMemory ..> Fingerprint
  class IAiLimits {
    <<interface>>
    +MinimumScoreForStories: double
    +MinimumScoreForEvidence: double
  }
  class ConfiguredAiLimits
  IAiLimits <|.. ConfiguredAiLimits
  MappingSuggestionService --> IAiLimits
  EvidenceService --> IAiLimits
  class IEmbeddingModel {
    <<interface>>
    +Name: string
    +EmbedAsync(texts: string[]) Task~float[][]~
  }
  class IRationaleWriter {
    <<interface>>
    +Name: string
    +WriteAsync(prompt: string) Task~string~
  }
  class MappingSuggestionService {
    +SuggestAsync(projectId: Guid) Task~int~
    +ShowMoreAsync(projectId: Guid, workItemId: Guid) Task~int~
    +ApproveAsync(projectId: Guid, suggestionId: Guid) Task
    +RejectAsync(projectId: Guid, suggestionId: Guid, reason: RejectionReason?, comment: string?) Task
  }
  class AiTask {
    <<enumeration>>
    Embedding
    Ranking
    Rationale
    EvidenceCheck
    GapDrafts
    RiskDrafts
    ImportFill
  }
  class IAiModels {
    <<interface>>
    +Embedding(task: AiTask) IEmbeddingModel
    +Writer(task: AiTask) IRationaleWriter
    +Reranker() IReranker?
    +Overview() IReadOnlyList~AiTaskModel~
  }
  class IReranker {
    <<interface>>
    +Name: string
    +RerankAsync(query, documents) IReadOnlyList~double~
  }
  class Reranking {
    +Candidates: int = 20$
    +BestAsync(reranker, query, scored, text, minimum, take)$ IReadOnlyList~Ranked~
  }
  IAiModels ..> IReranker : US-118
  Reranking ..> IReranker
  class ConfiguredAiModels {
    +Embedding(task: AiTask) IEmbeddingModel
    +Writer(task: AiTask) IRationaleWriter
    +Overview() IReadOnlyList~AiTaskModel~
  }
  ConfiguredAiModels ..|> IAiModels
  RationaleService --> IAiModels
  class AiEvaluation {
    -id: Guid
    -step: AiEvaluationStep
    -model: string
    -promptVersion: string
    -decisions: int
    -top1: double?
    -top3: double?
    -top10: double?
    -rejectedAboveLimit: double?
    -graded: int
    -averageGrade: double?
    -runBy: string
    -runAt: DateTime
    +ForMatching(...)$ AiEvaluation
    +ForRationales(model, promptVersion, grades, runBy, at)$ AiEvaluation
  }
  class AiEvaluationService {
    +EvaluateStoryMatchingAsync() Task~AiEvaluation~
    +RationaleSampleAsync() Task~IReadOnlyList~RationaleSample~~
    +GradeRationalesAsync(grades: IReadOnlyDictionary~Guid,int~) Task~AiEvaluation~
  }
  AiEvaluationService --> IAiModels
  AiEvaluationService ..> AiEvaluation
  class TrainingDataExport {
    +Validate(request: TrainingDataRequest)
    +WriteAsync(request: TrainingDataRequest, output: Stream) Task~int~
  }
  class TrainingDataRequest {
    +From: DateOnly?
    +To: DateOnly?
    +Kinds: TrainingKind[]
    +Includes(decidedAt: DateTime) bool
  }
  class Pseudonyms {
    +Organization(id: Guid) string
    +Project(organizationId: Guid, projectId: Guid) string
  }
  class PersonMask {
    <<static>>
    +Apply(text: string, names: string[])$ string
  }
  TrainingDataExport ..> TrainingDataRequest
  TrainingDataExport ..> Pseudonyms
  TrainingDataExport ..> PersonMask
  TrainingDataExport ..> AiSharing : MayUse
  class RationaleService {
    +WriteMissingAsync(take: int) Task~int~
  }
  class AiFeedbackService {
    +SetSharingAsync(share: bool) Task
    +ExportAsync() Task~string~
  }
  GitHubWorkItemSource ..|> IWorkItemSource
  WorkItemSyncService --> IWorkItemSource : github
  RequirementDocument "1" *-- "1..*" RequirementDocumentVersion : versions
  WorkItem "*" --> "0..1" RequirementDocument : document
  RequirementDocumentService --> IRequirementDocumentReaderFactory : readers
  IRequirementDocumentReaderFactory ..> IRequirementDocumentReader : For(extension, kind)
  IRequirementDocumentReaderFactory <|.. RequirementDocumentReaderFactory
  IRequirementDocumentReader <|.. ExcelRequirementReader
  IRequirementDocumentReader <|.. CsvRequirementReader
  IRequirementDocumentReader <|.. WordRequirementReader
  IRequirementDocumentReader <|.. UseCaseReader
  WorkItem "1" *-- "0..1" UseCaseSections : useCase
  WorkItemSyncService --> IWorkItemNotifier : notifier
  WorkItemSyncService --> ISecretProtector : secrets
  DataProtectionSecretProtector ..|> ISecretProtector
  RequirementLink "*" --> "1" WorkItem
  RequirementLink "*" --> "1" Requirement
  RequirementLink "*" --> "1" Project
  MappingSuggestion "*" --> "1" WorkItem
  MappingSuggestion "*" --> "1" Requirement
  MappingSuggestionService --> IEmbeddingModel : step 1
  RationaleService --> IRationaleWriter : step 2
  MappingSuggestion "*" --> "1" Requirement
  MappingSuggestion "*" --> "0..1" WorkItem
  %% ================= Feedback (US-063) =================
  class Feedback {
    -id: Guid
    -organizationId: Guid
    -userId: Guid
    -role: UserRole?
    -sentAt: DateTime
    -page: string
    -asA: string
    -iWant: string
    -soThat: string
    -rules: string?
    -examples: string?
    -screenshotFileName: string?
    -screenshotSha256: string?
    -status: FeedbackStatus
    -issueNumber: int?
    -issueUrl: string?
    -dismissReason: string?
    -decidedBy: string?
    -decidedAt: DateTime?
    +Send(...)$ Feedback
    +SuggestedIssueTitle() string
    +SuggestedIssueBody() string
    +IssueCreated(number: int, url: string, decidedBy: string, at: DateTime)
    +Dismiss(reason: string, decidedBy: string, at: DateTime)
  }
  class Screenshot {
    +FileName: string
    +ContentType: string
    +Content: byte[]
    +Sha256: string
    +Create(fileName: string, content: byte[])$ Screenshot
  }
  class FeedbackStatus {
    <<enumeration>>
    New
    IssueCreated
    Dismissed
  }
  class FeedbackService {
    +SendAsync(page, asA, iWant, soThat, rules, examples, screenshotName, screenshotContent) Task~Feedback~
    +CreateIssueAsync(feedbackId: Guid, title: string, body: string) Task~CreatedIssue~
    +DismissAsync(feedbackId: Guid, reason: string) Task
    +ListAsync() Task
  }
  class IFeedbackRepository {
    <<interface>>
  }
  class IFeedbackIssueWriter {
    <<interface>>
    +CreateAsync(title: string, body: string, labels: string[]) Task~CreatedIssue~
  }
  class GitHubFeedbackIssueWriter
  Feedback --> FeedbackStatus
  Feedback ..> Screenshot
  FeedbackService --> IFeedbackRepository
  FeedbackService --> IFeedbackIssueWriter
  IFeedbackIssueWriter <|.. GitHubFeedbackIssueWriter
```

### Risici, sikkerhed, audits og rapporter

```mermaid
classDiagram
  direction TB
  %% ================= Risici (US-042) =================
  OrganisationDocument "1" --> "0..*" DocumentLinkSuggestion : AI suggestions
  class Scan {
    -id: Guid
    -projectId: Guid
    -tool: string
    -fileName: string
    -sha256: string
    -scannedAt: DateTime
    -uploadedById: Guid?
    -source: ScanSource
    -commitSha: string?
    -version: string?
    -uploadTokenId: Guid?
    -new: int
    -fixed: int
    -open: int
    -openCritical: int
    +Create(projectId, tool, fileName, content, userId, at, source)$ Scan
    +FromPipeline(tokenId: Guid, commit: string?, version: string?)
    +Record(added: int, fixed: int, open: int, openCritical: int)
  }
  class ScanUploadToken {
    -id: Guid
    -projectId: Guid
    -name: string
    -hash: string
    -createdAt: DateTime
    -lastUsedAt: DateTime?
    -revokedAt: DateTime?
    +Create(projectId, name, userId, now)$ (ScanUploadToken, string)
    +HashOf(secret: string)$ string
    +Allows(projectId: Guid) bool
    +LimitReached(uploadsInTheLastHour: int)$ bool
    +Revoke(userId: Guid, now: DateTime)
  }
  Scan --> ScanUploadToken : sent with
  class ApprovalRequest {
    -id: Guid
    -organizationId: Guid
    -projectId: Guid
    -action: ApprovalAction
    -subjectId: Guid?
    -subjectStamp: string?
    -summary: string
    -payload: json
    -requestedById: Guid
    -requestedAt: DateTime
    -status: ApprovalStatus
    -decidedById: Guid?
    -decidedAt: DateTime?
    -decisionNote: string?
    +Create(organizationId, projectId, action, subjectId, stamp, summary, payload, requestedById, now)$ ApprovalRequest
    +Approve(approverId: Guid, now: DateTime)
    +Reject(approverId: Guid, reason: string, now: DateTime)
    +Withdraw(userId: Guid, now: DateTime)
    +Cancel(reason: string, now: DateTime)
    +ExpireIfDue(now: DateTime) bool
  }
  ApprovalRequest --> Project : waits in
  class OrganisationDocument {
    -id: Guid
    -organizationId: Guid
    -kind: OrganisationDocumentKind
    -title: string
    -ownerId: Guid
    -version: string
    -fileName: string
    -sha256: string
    -reviewDueOn: DateOnly?
    -removedAt: DateTime?
    +Create(organizationId, kind, title, ownerId, version, file, reviewDueOn, addedById, at)$ OrganisationDocument
    +UploadNewVersion(file, version, userId, at)
    +MarkReviewed(nextReviewOn, userId, at)
    +Link(frameworkId, requirementCode, userId, at) OrganisationDocumentLink
    +Unlink(linkId, userId, at)
    +Remove(userId, at)
    +IsReviewDue(today) bool
  }
  class OrganisationDocumentLink {
    -frameworkId: Guid
    -requirementCode: string
    -removedAt: DateTime?
  }
  class OrganisationDocumentVersion {
    -version: string
    -fileName: string
    -sha256: string
    -replacedAt: DateTime
  }
  OrganisationDocument "1" *-- "0..*" OrganisationDocumentLink : covers
  OrganisationDocument "1" *-- "0..*" OrganisationDocumentVersion : earlier files
  class ReportSnapshot {
    -id: Guid
    -organizationId: Guid
    -projectId: Guid?
    -kind: string
    -title: string
    -fileName: string
    -sha256: string
    -lockedById: Guid
    -lockedRole: UserRole?
    -lockedAt: DateTime
    -figures: string?
    +Lock(organizationId, projectId, kind, title, fileName, contentType, content, lockedById, role, at, figures)$ ReportSnapshot
    +Fingerprint(content: byte[])$ string
    +Matches(content: byte[]) bool
  }
  ReportSnapshot --> Project : locked for
  class StatusText {
    -id: Guid
    -projectId: Guid
    -part: string
    -text: string
    -isAiGenerated: bool
    -basis: string
    -model: string?
    -writtenAt: DateTime
    -changedById: Guid?
    -changedAt: DateTime?
    +Draft(projectId, part, text, basis, model, now)$ StatusText
    +Redraft(text, basis, model, now)
    +Accept(userId, basis, now)
    +Edit(text, userId, basis, now)
    +IsOutdated(currentBasis) bool
  }
  StatusText --> Project : management report text of
  class ReportSigning {
    -id: Guid
    -snapshotId: Guid
    -snapshotSha256: string
    -sealedAt: DateTime?
    -sealedSha256: string?
    -sealSubject: string?
    +Request(snapshot, requestedById, at)$ ReportSigning
    +Sign(role, signer, sha256, at) ReportSignature
    +Seal(sealedSha256, subject, thumbprint, at)
    +MaySign(member, role)$ bool
  }
  class ReportSignature {
    -role: SignatureRole
    -signerId: Guid
    -signerRole: UserRole?
    -signedAt: DateTime
  }
  class OrganisationSeal {
    -subject: string
    -thumbprint: string
    -notBefore: DateTime
    -notAfter: DateTime
    -protectedCertificate: string
    +WhyNotUsable(at) string?
    +Remove(at)
  }
  ReportSigning --> ReportSnapshot : signs
  ReportSigning "1" *-- "0..2" ReportSignature
  OrganisationSeal --> Organization : seals for
  class Finding {
    -id: Guid
    -projectId: Guid
    -tool: string
    -fingerprint: string
    -ruleId: string
    -severity: FindingSeverity
    -message: string
    -location: string?
    -state: FindingState
    -fixedAt: DateTime?
    -acceptedReason: string?
    +SeenIn(scanId: Guid)
    +MissingFrom(scanId: Guid, at: DateTime) bool
    +Accept(reason: string, userId: Guid, at: DateTime)
  }
  class ScanSource {
    <<enumeration>>
    Upload
    GitHubCodeScanning
    GitHubDependabot
    CiUpload
  }
  class IGitHubSecurityAlerts {
    <<interface>>
    +ReadAsync(repository: string, token: string?) Task~IReadOnlyList~GitHubAlertRead~~
  }
  Scan --> ScanSource
  class IScanImporter {
    <<interface>>
    +CanRead(fileName: string, content: byte[]) bool
    +Read(content: byte[]) ScanReport
  }
  class SarifScanImporter
  SarifScanImporter ..|> IScanImporter
  class Risk {
    -id: Guid
    -version: uint
    -projectId: Guid
    -title: string
    -description: string
    -likelihood: int
    -impact: int
    -residualLikelihood: int?
    -residualImpact: int?
    -ownerId: Guid
    -treatment: RiskTreatment
    -status: RiskStatus
    -acceptedReason: string?
    -acceptedById: Guid?
    -closedReason: string?
    -lastReviewedAt: DateTime?
    -measures: List~RiskMeasure~
    -actions: List~RiskAction~
    +Score: int
    +Level: RiskLevel
    +Update(...) IReadOnlyList~ProjectChange~
    +Accept(reason: string, userId: Guid, at: DateTime) ProjectChange
    +Close(reason: string, at: DateTime) ProjectChange
    +MarkReviewed(userId: Guid, at: DateTime)
    +IsReviewDue(now: DateTime) bool
    +AddMeasure(requirementId: Guid?, workItemId: Guid?) RiskMeasure
    +AddAction(title: string, ownerId: Guid, dueOn: DateOnly?, userId: Guid, at: DateTime) RiskAction
    +LinkAction(actionId: Guid, workItemId: Guid?, evidenceId: Guid?) RiskActionLink
    +CompleteAction(actionId: Guid, hasProof: bool, userId: Guid, at: DateTime)
    +OverdueActions(today: DateOnly) int
  }
  class RiskTraces {
    <<static>>
    +For(risk: Risk, compliance: ProjectCompliance)$ RiskTrace
    +ByRequirement(risks: IEnumerable~Risk~, requirementsOfStory: ILookup~Guid,Guid~)$ IReadOnlyDictionary~Guid,IReadOnlyList~RiskReference~~
  }
  RiskTraces ..> Risk
  class RiskMeasure {
    -id: Guid
    -riskId: Guid
    -requirementId: Guid?
    -workItemId: Guid?
  }
  class RiskAction {
    -id: Guid
    -riskId: Guid
    -title: string
    -ownerId: Guid
    -dueOn: DateOnly?
    -status: RiskActionStatus
    -createdById: Guid
    -createdAt: DateTime
    -doneById: Guid?
    -doneAt: DateTime?
    -links: List~RiskActionLink~
    +IsOverdue(today: DateOnly) bool
  }
  class RiskActionLink {
    -id: Guid
    -actionId: Guid
    -workItemId: Guid?
    -evidenceId: Guid?
  }
  class RiskActionStatus {
    <<enumeration>>
    Planned
    InProgress
    Done
  }
  Risk "1" *-- "0..*" RiskAction
  RiskAction "1" *-- "0..*" RiskActionLink
  Risk "1" *-- "*" RiskMeasure : measures
  RiskMeasure "*" --> "0..1" Requirement
  RiskMeasure "*" --> "0..1" WorkItem
  %% ================= Security events (US-073) =================
  class SecurityEvent {
    -id: Guid
    -projectId: Guid
    -kind: SecurityEventKind
    -title: string
    -awareAt: DateTime
    -fixAvailableAt: DateTime?
    -earlyWarningSentAt: DateTime?
    -notificationSentAt: DateTime?
    -finalReportSentAt: DateTime?
    -closedAt: DateTime?
    -closedReason: string?
    -disclosedAt: DateTime?
    -upgradedAt: DateTime?
    -upgradeReason: string?
    -firstAwareAt: DateTime?
    +IsReportable: bool
    +IsVulnerability: bool
    +Record(...)$ SecurityEvent
    +DueAt(report: SecurityReportKind) DateTime?
    +Status(report: SecurityReportKind, now: DateTime) SecurityReportStatus
    +MarkSent(report: SecurityReportKind, sentAt: DateTime, reference: string, now: DateTime)
    +MarkFixAvailable(at: DateTime, now: DateTime)
    +Close(userId: Guid, now: DateTime, reason: string?)
    +MarkDisclosed(at: DateTime, now: DateTime)
    +Upgrade(reportableAt: DateTime, reason: string, userId: Guid, now: DateTime)
  }
  class SecurityEventKind {
    <<enumeration>>
    ActivelyExploitedVulnerability
    SevereIncident
    VulnerabilityNotExploited
    IncidentNotSevere
  }
  class SecurityReportKind {
    <<enumeration>>
    EarlyWarning
    Notification
    FinalReport
  }
  class SecurityEventService {
    +RecordAsync(...) Task~SecurityEvent~
    +MarkSentAsync(...) Task
    +MarkFixAvailableAsync(...) Task
    +MarkDisclosedAsync(...) Task
    +UpgradeAsync(...) Task
    +CloseAsync(...) Task
  }
  class ISecurityEventRepository {
    <<interface>>
  }
  class SecurityEventSuggestion {
    -id: Guid
    -projectId: Guid
    -key: string
    -title: string
    -source: SuggestionSource
    -sourceName: string
    -kind: SecurityEventKind
    -upgradeEventId: Guid?
    -findingIds: List~Guid~
    -learnedAt: DateTime
    -status: SuggestionStatus
    -dismissedReason: string?
    -eventId: Guid?
    +Create(...)$ SecurityEventSuggestion
    +Accept(userId: Guid, now: DateTime)
    +Dismiss(reason: string, userId: Guid, now: DateTime)
    +Supersede(reason: string, now: DateTime)
  }
  class ExploitedList {
    -name: string
    -cves: List~string~
    -fetchedAt: DateTime?
    -lastError: string?
    +Refreshed(cves: string[], at: DateTime)
    +Failed(error: string, at: DateTime)
  }
  class SuggestionMatcher {
    <<static>>
    +Match(...)$ SecurityEventSuggestion[]
  }
  class SecurityEventSuggestionService {
    +MatchAsync(...) Task
    +RefreshAsync() Task
    +RecordAsync(...) Task
    +DismissAsync(...) Task
  }
  class IExploitedVulnerabilityList {
    <<interface>>
    +FetchAsync() Task~string[]~
  }
  IExploitedVulnerabilityList <|.. KevExploitedList
  IExploitedVulnerabilityList <|.. EuvdExploitedList
  SecurityEventSuggestion --> SecurityEventKind
  SecurityEventSuggestion ..> SecurityEvent : upgrade or recorded
  SecurityEventSuggestionService ..> SuggestionMatcher
  SecurityEventSuggestionService --> IExploitedVulnerabilityList
  SecurityEventSuggestionService --> SecurityEventService
  ScanService --> SecurityEventSuggestionService : after import
  class Sbom {
    -id: Guid
    -projectId: Guid
    -productVersion: string
    -format: string
    -fileName: string
    -sha256: string
    -importedAt: DateTime
    -uploadedById: Guid
    +Summary: string
    +Create(projectId, productVersion, format, fileName, content, components, userId, at)$ Sbom
  }
  class SbomComponent {
    -id: Guid
    -name: string
    -version: string?
    -packageUrl: string?
    -license: string?
    -supplier: string?
    +IsNamedIn(text: string?) bool
  }
  class ISbomImporter {
    <<interface>>
    +CanRead(fileName: string, content: byte[]) bool
    +Read(content: byte[]) SbomRead
  }
  class SbomService {
    +UploadAsync(projectId, productVersion, fileName, content) Sbom
    +ForProjectAsync(projectId, version) SbomOverview?
    +FileAsync(projectId, sbomId)
    +Latest(sboms)$ Sbom[]
    +Match(sbom, openFindings)$ SbomComponentView[]
  }
  Sbom "1" *-- "0..*" SbomComponent
  Sbom --> Project
  SbomService ..> ISbomImporter : picks by content
  ISbomImporter <|.. CycloneDxSbomImporter
  ISbomImporter <|.. SpdxSbomImporter
  SbomService ..> Finding : marks components (US-079 R6)
  class RiskImport {
    -id: Guid
    -projectId: Guid
    -fileName: string
    -sha256: string
    -createdById: Guid
    -createdAt: DateTime
    -confirmedAt: DateTime?
    -importedCount: int
    +Create(projectId, fileName, content, userId, at)$ RiskImport
    +Confirm(importedCount: int, at: DateTime)
  }
  class RiskImportService {
    +UploadAsync(projectId, fileName, content) RiskImport
    +PreviewAsync(projectId, importId) RiskImportPreview
    +ConfirmAsync(projectId, importId, importAnyway) int
  }
  class IRiskSheetReader {
    <<interface>>
    +CanRead(fileName: string, content: byte[]) bool
    +Read(content: byte[]) string[][]
  }
  RiskImport --> Project
  RiskImportService ..> IRiskSheetReader
  IRiskSheetReader <|.. CsvRiskSheetReader
  IRiskSheetReader <|.. XlsxRiskSheetReader
  RiskImportService ..> Risk : creates (US-049)
  class PhaseGate {
    <<record>>
    +Name: string
    +From: LifecyclePhase
    +To: LifecyclePhase
    +Checks: GateCheck[]
    +IsMet: bool
    +Pass(reason: string?) string?
    +Describe(change: ProjectChange, reason: string?) string
  }
  class GateCheck {
    <<record>>
    +Key: string
    +Text: string
    +State: GateCheckState
  }
  class PhaseGates {
    +NextAsync(projectId) PhaseGate?
    +ForAsync(organization, project, to) PhaseGate?
    +DevelopmentChecks(project, unclassified, risks)$ GateCheck[]
    +ReleaseChecks(facts: ReleaseFacts)$ GateCheck[]
  }
  PhaseGates ..> ComplianceQueries : coverage and evidence (US-072)
  PhaseGates ..> IScanRepository : open findings
  PhaseGates ..> ISbomRepository : SBOM
  class ActivityLogExportService {
    +ExportAsync(query, scope, projectId, format) ActivityExportFile?
    +Period(query, today)$ (DateOnly, DateOnly)
    +Rows(entries, subjects, users)$ string[][]
  }
  class CsvFile {
    <<static>>
    +Write(header, rows)$ byte[]
    +Cell(value: string)$ string
  }
  ActivityLogExportService ..> ActivityLogQueries : same filters (US-055)
  ActivityLogExportService ..> CsvFile
  ActivityLogExportService ..> IPdfWriter
  class RiskAssessmentReport {
    <<static>>
    +Build(project, risks, names, madeBy, now)$ ReportDocument
    +Sorted(risks)$ Risk[]
    +Criteria()$ ReportRow[]
    +NextReview(risk)$ DateTime
  }
  ReportFiles ..> RiskAssessmentReport : US-054
  class StatementOfApplicability {
    <<static>>
    +IsIso27001(framework)$ bool
    +Controls(projects: SoaProject[])$ SoaControl[]
    +Build(organization, framework, projects, madeBy, now)$ ReportDocument
  }
  class SoaControl {
    <<record>>
    +Code: string
    +Title: string
    +Applicable: bool
    +NotApplicable: string[]
    +Implementation: string
    +HowMet: string[]
  }
  class StatementOfApplicabilityQueries {
    +ForOrganizationAsync() (Organization, Framework, SoaProject[])?
  }
  StatementOfApplicability ..> SoaControl
  StatementOfApplicabilityQueries ..> ComplianceQueries : per project (US-053)
  ReportFiles ..> StatementOfApplicability
  class Audit {
    -id: Guid
    -projectId: Guid
    -kind: AuditKind
    -scope: string
    -heldOn: DateOnly
    -auditorName: string
    -auditorCompany: string?
    -result: AuditResult
    -reportFileName: string
    -reportSha256: string
    -certificateNumber: string?
    -certificateValidTo: DateOnly?
    -correctsAuditId: Guid?
    +Record(...)$ Audit
    +GiveCertificate(number, issuer, validFrom, validTo)
    +AddFinding(title, ownerId, dueOn) AuditFinding
    +CertificateOn(day) CertificateState?
  }
  class AuditFinding {
    -id: Guid
    -title: string
    -ownerId: Guid
    -dueOn: DateOnly
    -closedAt: DateTime?
    -closeReason: string?
    -evidenceId: Guid?
    +Close(reason, evidenceId, userId, at)
    +IsOverdue(today) bool
  }
  class AuditService {
    +RecordAsync(projectId, input, fileName, content) Audit
    +CloseFindingAsync(projectId, findingId, reason, evidenceId)
    +ForProjectAsync(projectId) AuditOverview?
  }
  Audit "1" *-- "0..*" AuditFinding
  Audit --> Project
  Audit --> Audit : corrects (US-134 R4)
  AuditService ..> Audit
  class AuditPackageService {
    +CreateAsync(projectId, frameworks, from, to) ReportSnapshot
    +Period(from, to, today)$ (DateOnly, DateOnly)
    +Contents(...)$ string
    +Zip(parts)$ byte[]
  }
  AuditPackageService ..> ReportFiles : the reports (US-076)
  AuditPackageService ..> ReportSnapshot : kept as a locked report
  class EvidenceCheck {
    -id: Guid
    -evidenceId: Guid
    -requirementId: Guid
    -aiVerdict: EvidenceVerdict
    -missing: string
    -quotes: string
    -evidenceFingerprint: string
    -status: EvidenceCheckStatus
    -decidedVerdict: EvidenceVerdict?
    -decisionReason: string?
    +Confirm(userId, role, at)
    +Overrule(verdict, reason, userId, role, at)
    +RefutesEvidence: bool
  }
  EvidenceCheck --> Evidence : US-038
  EvidenceCheckService ..> EvidenceCheck
  class RiskDraft {
    -id: Guid
    -projectId: Guid
    -title: string
    -threat: string
    -asset: string
    -likelihood: int
    -impact: int
    -basedOn: string
    -reasoning: string
    -status: RiskDraftStatus
    -riskId: Guid?
    +Accept(riskId, userId, role, at)
    +Discard(reason, userId, role, at)
  }
  class RiskDraftService {
    +DraftAsync(projectId) RiskDraftRun
    +AcceptAsync(projectId, draftId, input) Risk
    +DiscardAsync(projectId, draftId, reason)
    +Keep(drafted, risks, drafts)$
  }
  RiskDraftService ..> RiskDraft : US-112
  RiskDraft --> Risk : accepted as
  class RequirementMapping {
    -id: Guid
    -organizationId: Guid
    -fromVersionId: Guid
    -toVersionId: Guid
    -fromRequirementId: Guid
    -toRequirementId: Guid
    -strength: MappingStrength
    -score: double
    -status: SuggestionStatus
    -projectIds: Guid[]
    -checkModel: string?
    -differs: string?
    +IsChecked: bool
    +Checked(strength, differs, model)
    +AppliesTo(projectId: Guid) bool
    +LimitTo(projectIds: Guid[]) bool
    +Approve(userId, role, at)
    +Reject(reason, comment, userId, role, at)
    +StrengthOf(score)$ MappingStrength
  }
  class CrossMappingService {
    +ForPairAsync(from, to) CrossMappingView
    +SuggestAsync(from, to) int
    +ApproveAsync(mappingId)
    +RejectAsync(mappingId, reason, comment)
  }
  CrossMappingService ..> RequirementMapping : US-037
  class IIndustryProfile {
    <<interface>>
    +Industry: Industry
    +For(productsUseAi, frameworks) IndustryProfile
  }
  class IndustryProfiles {
    +For(industry, productsUseAi) IndustryProfile
  }
  class IndustryProfileService {
    +ViewAsync() IndustryView
    +ChooseAsync(industry, productsUseAi)
  }
  IndustryProfiles o-- IIndustryProfile : US-080
  class DiagramContent {
    +Format: DiagramFormat
    +Elements: List~DiagramElement~
    +Links: List~DiagramLink~
    +TotalElements: int
    +Text() string
  }
  class IDiagramReader {
    <<interface>>
    +Format: DiagramFormat
    +Read(content) DiagramContent
  }
  class DiagramReaders {
    +Read(contentType, content) DiagramContent
  }
  DiagramReaders o-- IDiagramReader : US-149
  IDiagramReader ..> DiagramContent
  IndustryProfileService ..> IndustryProfiles
  IndustryProfileService ..> Organization : industry
  RequirementMapping --> Requirement : from and to
  PhaseGate "1" *-- "1..*" GateCheck
  PhaseGates ..> PhaseGate : works out (US-071)
  SecurityEvent --> SecurityEventKind
  SecurityEvent ..> SecurityReportKind
  SecurityEventService --> ISecurityEventRepository
  Audit "1" *-- "0..1" AuditReportFile : report
  %% ================= Reports (US-056) =================
  class TechnicalDocumentationQueries {
    +DraftAsync(projectId: Guid) Task~GeneratedDocument?~
    +CraOf(compliance: ProjectCompliance)$ FrameworkCompliance?
  }
  class GeneratedDocument {
    +FileName: string
    +Blocks: DocumentBlock[]
  }
  class DocumentBlock {
    +Kind: DocumentBlockKind
    +Text: string
  }
  class IDocumentWriter {
    <<interface>>
    +ToDocx(document: GeneratedDocument) byte[]
  }
  class OpenXmlDocumentWriter
  TechnicalDocumentationQueries --> ComplianceQueries
  TechnicalDocumentationQueries --> RiskQueries
  TechnicalDocumentationQueries ..> GeneratedDocument
  GeneratedDocument *-- DocumentBlock
  IDocumentWriter <|.. OpenXmlDocumentWriter
```

### Enums

```mermaid
classDiagram
  direction TB
  %% ================= Enums =================
  class Sector {
    <<enumeration>>
    Energy
    Transport
    Banking
    FinancialMarketInfrastructure
    Health
    DrinkingWater
    WasteWater
    DigitalInfrastructure
    IctServiceManagement
    PublicAdministration
    Space
    PostalAndCourier
    WasteManagement
    Chemicals
    Food
    Manufacturing
    DigitalProviders
    Research
    Other
  }
  class OrganizationSize {
    <<enumeration>>
    Micro
    Small
    Medium
    Large
  }
  class UserRole {
    <<enumeration>>
    Admin
    ComplianceManager
    Developer
    Auditor
  }
  class LifecyclePhase {
    <<enumeration>>
    Planning
    Development
    Released
    EndOfSupport
  }
  class ProjectClassification {
    -id: Guid
    -projectId: Guid
    -frameworkId: Guid
    -class: string
    -reason: string
    -classifiedById: Guid
    -classifiedRole: UserRole?
    -classifiedAt: DateTime
    +Create(...)$ ProjectClassification
  }
  class ClassificationService {
    +ClassifyAsync(projectId: Guid, frameworkId: Guid, classCode: string, reason: string) Task
    +ForProjectAsync(projectId: Guid) Task
  }
  class RegulationClasses {
    <<static>>
    +For(framework: Framework)$ ClassifiableRegulation?
  }
  ClassificationService --> RegulationClasses
  class FrameworkScope {
    <<enumeration>>
    Organization
    Project
  }
  class CatalogSource {
    <<enumeration>>
    BuiltIn
    Imported
  }
  class FrameworkVersionStatus {
    <<enumeration>>
    Draft
    Active
  }
  class ActivityAction {
    <<enumeration>>
    OrganizationCreated
    UserSignedIn
    UserSignedOut
    CatalogImported
    CatalogActivated
    FrameworkEnabled
    FrameworkDisabled
    ProjectFrameworkAdded
    ProjectFrameworkRemoved
    ProjectFrameworkVersionChanged
    ProjectUpdated
    ProjectPhaseChanged
  }
  class MappingSource {
    <<enumeration>>
    Manual
    AiApproved
  }
  class WorkItemType {
    <<enumeration>>
    UserStory
    Requirement
    UseCase
    Task
    Bug
    Epic
  }
  class WorkItemSource {
    <<enumeration>>
    GitHub
    Document
  }
  class WorkItemState {
    <<enumeration>>
    Open
    Closed
    Removed
  }
  class SuggestionStatus {
    <<enumeration>>
    Pending
    Approved
    Rejected
    Superseded
    RejectionUndone
  }
  class RejectionReason {
    <<enumeration>>
    NotRelevant
    WrongRequirement
    TooBroad
    AlreadyMapped
    InsufficientInformation
    Other
  }
```

## Designvalg

- **User stories læses fra teamets eget værktøj.** `IWorkItemSource` er adapteren (B11); `GitHubWorkItemSource` læser issues med projektets label via GitHubs REST API uden nøgle og forstår BDD-skabelonen (`### Rules`, `### Examples`, `### Gherkin`). `WorkItemSyncService` tilføjer, opdaterer og markerer (`Closed`, `Removed`) og sletter aldrig. "Sync now" og en baggrundsjob (`ScheduledWorkItemSync`, hvert 15. minut) kører den samme sync, og åbne projektsider får besked via SignalR (`IWorkItemNotifier`). En planlagt sync logges uden bruger (`userId` er null = systemet) (B25). (US-018)
- **Private repositories læses med en krypteret nøgle.** Domænet ser kun den krypterede tekst (`GitHubLink.EncryptedToken`). `ISecretProtector` krypterer med ASP.NET Core Data Protection, og nøglerne ligger i tabellen `DataProtectionKeys`. Nøglen tjekkes hos GitHub, før den gemmes, og den vises, logges og sendes aldrig tilbage til siden (B26). (US-031)
- **Projektsiden har faner.** Overview, Frameworks, Product requirements (indtil US-104 "User stories") og Activity har hver sin adresse (`/Projects/Details/{id}/{tab}`) og samme header. Activity viser projektets logposter (alle med projektet som `subjectId`), nyeste først, med `details`. En handling, der fejler, sender brugeren tilbage til sin egen fane (`[OnDomainError(Tab = ...)]`). (US-022)
- **En version kan gælde fra en dato.** `AppliesFrom` sættes på kladden og låses ved aktivering. `CurrentVersion(today)` er den aktive version, der senest begyndte at gælde. Har ingen version startet endnu, bruges den første kommende. "I dag" kommer fra appens ur (`TimeProvider.Today()`), så testene kan styre datoen. Projekter flyttes ikke automatisk, men kan forberede sig ved at vælge en kommende version (B27). (US-035)
- **Krav og user stories kobles pr. projekt.** `RequirementLink` er sit eget aggregat og laves i hånden indtil videre. Senere skal godkendte AI-forslag lave samme slags kobling (US-020). En kobling slettes aldrig, den får `removedAt`. Kun aktive koblinger tæller som dækning. Compliance-fanen har én under-fane pr. framework (`/Projects/Details/{id}/compliance/{slug}`) med krav, koblede stories og dækning. (US-019, US-021, US-041)
- **CRA's krav følger med trackeren.** Bilag I (del I og II, 22 krav) er seed-data på den indbyggede CRA-version 1, med faste id'er, den officielle tekst fra EUR-Lex, en `group` pr. del og en `reference` til bilaget. Et krav kan markeres "Not applicable" for et projekt med en begrundelse (`RequirementApplicability`) og tæller så ikke med i dækningen. (US-043)
- **AI-forslag i to trin, og modellen kan skiftes.** Trin 1: en embedding-model (`IEmbeddingModel`) scorer hvert krav mod hver story, og de 4 bedste bliver `MappingSuggestion`. Trin 2: en lille chat-model (`IRationaleWriter`) skriver begrundelsen i baggrunden (`RationaleWorker`). Hvilken server og hvilke modeller der bruges, står i `Ai:*`, og der er adaptere til Ollama og til OpenAI-kompatible servere. Hvert forslag gemmer model og prompt-version, og en godkendelse bliver til et `RequirementLink` med kilden `AiApproved` (B29). (US-020, US-036)
- **Hvert projekt har et risikoregister.** `Risk` har sandsynlighed og konsekvens fra 1 til 5. Niveauet beregnes: 1–4 Low, 5–9 Medium, 10–16 High, 20–25 Critical. En risiko har en ejer og en behandling og kan få en valgfri restrisiko. Den kobles til de krav og user stories, der mindsker den (`RiskMeasure`). En risiko slettes aldrig, den lukkes med en begrundelse. Efter 12 måneder uden review vises "Review due" (B30). (US-042)
- **Roller styrer, hvad et medlem må, og en beslutning husker rollen.** `RolePermissions` er rettighedstabellen, og hvert brugsscenarie spørger `CurrentMember.RequireAsync(Permission)`. Logposter, AI-beslutninger, koblinger, "not applicable", accepterede risici og aktiverede versioner gemmer rollen på beslutningstidspunktet, så en senere op- eller nedgradering ikke ændrer fortiden. System-admin er en Keycloak-rolle (`ICurrentUser.IsSystemAdmin`) og har kun adgang til organisationer og medlemmer (B31). (US-009, US-010)
- **Evidens hører til kravet i et projekt i MVP'en.** `Evidence` er sit eget aggregat ligesom `RequirementLink`. Det er et link eller en fil (højst 10 MB, PDF/PNG/JPG/TXT/CSV/MD) med SHA-256 og eventuelt en "gyldig til"-dato. Filens indhold ligger i sin egen tabel (`EvidenceDocuments`), så listen aldrig henter filerne. Evidens slettes aldrig, den får `removedAt`. `Control` og `Release` er ikke bygget (B33, B165). (US-057)
- **Koblingsklasser med data.** `RequirementLink` registrerer via `MappingSource`, om koblingen er lavet manuelt eller via et godkendt AI-forslag.
- **Ikke bygget (B165).** `Control`, `RequirementControl`, `RequirementAssessment` og `Release` fra domænemodellen findes ikke i koden og er taget ud af diagrammet:
  - ISO 27001's kontroller er krav i Annex A. Statement of Applicability (US-053) og arv fra organisationsområdet (US-115) gør det, `Control` skulle.
  - En vurdering er koblede stories, evidens og "Not applicable" med begrundelse (B33).
  - En SBOM hører til et versionsnummer (B87), ikke til en `Release`.
- **Revisoradgang er tidsbegrænset.** `AuditorGrant` giver en ekstern revisor læseadgang til ét projekt i højst 30 dage via en invitation og kan trækkes tilbage. (US-182, US-196)
- **Påmindelser sendes én gang.** `Reminder` er én mail til én bruger om én ting med en frist. Den prøves højst 5 gange, og fristerne for CRA- og NIS2-indberetning kan ikke slås fra. (US-183)
- **Svar i NIS2-gap-analysen erstattes, de ændres ikke.** Et nyt `GapAnswer` på samme krav erstatter det gamle (`replacedAt`), så en ny vurdering kan sammenlignes med den forrige. (US-190)
- **Tjeklisterne er indbyggede eller organisationens egne.** `ChecklistItem` er et punkt for en livsfase; de indbyggede ligger i koden, organisationens egne er `OrganisationChecklistItem`. Projektets afkrydsninger er `ProjectChecklistEntry`. (US-047, US-194)
- **Frameworkversioner låses ved aktivering.** Når `status` er `Active`, kan `requirements` ikke ændres. Så kan en mapping nøjes med at pege på et `Requirement`, fordi teksten bag aldrig ændrer sig. En rettelse er en ny `FrameworkVersion`.
- **En ny upload er en kladde.** `IRequirementExtractor` (PdfPig, ingen AI) finder linjer, der starter med en nummereret kode som `A.5.15`, og lægger dem i kladden. Medlemmet retter, sletter og tilføjer krav og aktiverer så versionen (mindst ét krav). `CurrentVersion` er den senest aktiverede version og er `null`, mens frameworket kun har en kladde; `LatestVersion` er den nyeste upload. Projekter kan kun bruge aktive versioner, og en upload flytter ingen projekter (B24). (US-007)
- **`OrganizationFramework` og `ProjectFramework` peger på en version**, ikke et framework. Klassenavnene er beholdt, fordi de stadig beskriver "hvilket framework er valgt"; versionen er detaljen.
- **`Framework` indeholder ingen kravtekst.** Den er kun navn og niveau, så den kan seedes som fælles referencedata uden ophavsretlige problemer.
- **`ActivityLogEntry` er append-only.** Ingen opdatering eller sletning, heller ikke for Admin.
- **Enums gemmes som tekst** i databasen (`.HasConversion<string>()`), så nye værdier ikke forskyder eksisterende data.
- **`SourceSystem` indeholder kun det, der virker.** Azure DevOps, Jira og Internal tilføjes, når adapterne findes.
- **Integration** (`IWorkItemSource` og adaptere) tilføjes, når den første story om GitHub-integration tages ind.
- **`Organization.Create` er en statisk fabriksmetode** i stedet for en offentlig constructor, så en organisation ikke kan oprettes, uden at reglerne er tjekket. (US-001)
- **Validering deles i to.** Regler for de enkelte felter (navn, CVR-format, sektor) ligger som guard clauses i `Organization.Create`. Regler, der kræver kendskab til andre organisationer (unikt CVR), ligger i `OrganizationService`. (US-001)
- **Repositories er interfaces i Application-laget.** De beskriver kun, hvad der skal kunne gemmes og slås op. Implementeringen ligger i Infrastructure (EF Core og PostgreSQL), og testene har en in-memory-udgave. (US-001, US-002)
- **`IActivityLogRepository` har kun `AppendAsync`.** Der findes ingen metode til at ændre eller slette logposter, så append-only håndhæves af selve interfacet. (US-001)
- **Repositories gemmer ikke selv.** De registrerer kun ændringer. `IUnitOfWork.SaveChangesAsync` gemmer det hele i én transaktion, så en organisation og logposten for dens oprettelse enten gemmes sammen eller slet ikke. (US-002)
- **Databasens nøgler holdes ude af domænet.** `User.organizationId` findes kun som fremmednøgle i databasen, og `ActivityLogEntry` får et fortløbende id, som kun databasen kender (shadow properties). Domæneklasserne er derfor uændrede. (US-002)
- **Connection string ligger aldrig i repoet.** Den læses fra miljøvariablen `ConnectionStrings__ComplianceTracker`. Integrationstestene starter deres egen PostgreSQL-container med Testcontainers. (US-002)
- **Web-UI'et er en tynd skal.** `OrganizationsController` (ASP.NET Core MVC) oversætter kun mellem formularen og `OrganizationService`. Fejlbeskeder kommer fra `DomainException`, så reglerne kun findes ét sted. Web-laget er ikke med i diagrammet, fordi det ikke er en del af modellen. (US-003)
- **Formularer kræver antiforgery-token** (`[ValidateAntiForgeryToken]`), så kun formularer fra applikationen selv kan oprette data (ASVS V3.5.1). (US-003)
- **Brugere genkendes på `externalId`**, Keycloaks `sub`-claim, og aldrig på navn eller e-mail, som kan ændres eller deles (ASVS V10.5.2). Kolonnen har et unikt index. (US-004)
- **`UserIdentity` er den indloggede persons identitet**, som Web-laget laver ud fra login-cookien og giver videre til Application og Domain. Domænet ved ikke, at den kommer fra Keycloak. (US-004)
- **Én organisation pr. bruger.** `OrganizationService` afviser en anden organisation for samme bruger, og en bruger kan kun se sin egen (andre giver 404). (US-004)
- **Log ind og log ud logges af `UserActivityService`.** Første login logges ikke, fordi brugeren endnu ikke har en organisation; oprettelsen logges i stedet som `OrganizationCreated`. (US-004)
- **Frameworks uploades som PDF.** En version er et dokument med versionsnummer, filnavn, størrelse og SHA-256-fingeraftryk. Kravene trækkes først ud af PDF'en i US-007; indtil da er `requirements`, `status` og `activatedAt` ikke i brug. (US-005)
- **`CatalogFile` er et value object**, som kun kan oprettes med en gyldig PDF på højst 20 MB og et renset filnavn. Reglerne for filer findes derfor ét sted (ASVS V5.2.1, V5.2.2, V5.3.2). (US-005)
- **Et framework har altid mindst én version**, og versionsnumrene tælles af `Framework` selv. En version ændres aldrig; en ny upload er en ny version, og `CurrentVersion` er den nyeste. (US-005)
- **PDF'en gemmes i sin egen tabel** (`CatalogDocuments` i Infrastructure), så lister over frameworks ikke henter filindholdet. Domænet kender kun fingeraftrykket. (US-005)
- **Alle opslag filtrerer på organisationen.** `IFrameworkRepository` tager altid `organizationId`, så en bruger aldrig kan hente en anden organisations filer, heller ikke ved at gætte et id (ASVS V8.2.2). (US-005)
- **Logposter kan pege på det, de handler om** via `subjectId`, fx frameworkversionen ved `CatalogImported`. (US-005)
- **Et projekt kræver navn og tilsigtet formål.** Det tilsigtede formål afgør, hvilke krav der gælder (CRA Annex VII, punkt 1(a)). Beskrivelse og scope er valgfri, og fasen starter som `Planning`. Navnet er unikt i organisationen uden hensyn til store og små bogstaver; det tjekkes i `ProjectService`. (US-008)
- **`LifecyclePhase` dækker hele produktets levetid**: `Planning`, `Development`, `Released` og `EndOfSupport`. De erstatter de tidligere foreslåede `Design`, `Maintenance` og `Retired` (B19). (US-008)
- **Indbyggede frameworks har ingen ejer.** CRA og AI Act seedes af en migration med faste id'er, `ownerOrganizationId = null`, én version uden fil og uploader og et link til den officielle tekst på EUR-Lex i `sourceReference`. Kravene seedes ikke endnu (B20). (US-006)
- **Indbyggede frameworks kan ikke ændres.** `Framework.AddVersion` afviser dem (`IsBuiltIn`), og `IFrameworkRepository.GetAsync` finder kun organisationens egne frameworks, så upload af en ny version giver en fejl. (US-006)
- **At slå et framework til er en `OrganizationFramework`-række.** Slås det fra, sættes `disabledAt`; rækken slettes aldrig, så historikken bevares, og slås det til igen, oprettes en ny række. Begge dele logges som `FrameworkEnabled`/`FrameworkDisabled` med versionen som `subjectId`. `ListAsync` viser organisationens egne frameworks og de indbyggede, der er slået til. (US-006)
- **Et projekt følger én version af hvert framework.** `Project` holder sine `ProjectFramework`-rækker og afviser en anden version af et framework, det allerede bruger. Databasen har samme regel som et unikt index på projekt og framework for aktive rækker. `frameworkId` gemmes ved siden af versionen, så reglen er nem at tjekke. (US-011)
- **Versionsskift og fjernelse bevarer historikken.** Et versionsskift sætter `removedAt` på den gamle række og opretter en ny; en fjernelse sætter kun `removedAt`. Rækker slettes aldrig. (US-011)
- **Projektet vælger blandt organisationens frameworks**: de uploadede og de indbyggede, der er slået til (`IFrameworkRepository.GetAvailableAsync`). Et indbygget framework kan ikke slås fra, mens projekter bruger det. (US-011)
- **En ny version flytter kun de valgte projekter.** `FrameworkService.UploadVersionAsync` tager de projekter, brugeren har krydset af, og gemmer versionen og versionsskiftene i én transaktion. De andre projekter beholder deres version. (US-011)
- **Logposter om projektets frameworks peger på projektet** (`subjectId`). Framework og versioner står i `ProjectFramework`-rækkerne med samme tidspunkt og bruger. (US-011)
- **Services læser tiden fra `TimeProvider`**, ikke fra `DateTime.UtcNow`. Appen bruger systemets ur; testene sætter et fast tidspunkt, så de kan tjekke, at hver logpost har præcis det tidspunkt, handlingen skete (B22). (US-016)
- **Størrelse er påkrævet ligesom sektor.** `Organization.Create` tager `OrganizationSize?` og afviser `null` med "Size is required"; formularen starter med "-- Choose size --". (US-016)
- **Den indloggede bruger findes ét sted.** `ICurrentUser` er personen bag forespørgslen (Web læser den fra login-cookien). `CurrentMember` slår brugerens organisation op én gang pr. forespørgsel. Use cases og queries får dem via dependency injection og tager ikke længere brugeren som parameter, så ingen use case kan handle for en anden bruger ved en fejl. (US-029)
- **Use cases ændrer, queries læser.** `...Service` ændrer data; `OrganizationQueries`, `FrameworkQueries` og `ProjectQueries` læser data til siderne og filtrerer altid på brugerens organisation. Controllere afhænger kun af disse og aldrig af repositories (testet i `ApplicationStructure.feature`). (US-029)
- **Logposter skrives kun af `IActivityLogger`**, der udfylder bruger, organisation og tidspunkt. Domain events er fravalgt indtil videre (B23). (US-029)
- **Hvert lag registrerer sig selv** med `AddApplication()` og `AddInfrastructure()`. Containeren tjekker ved opstart, at alle services og controllere kan oprettes. Keycloak-indstillingerne er en `KeycloakOptions`-klasse, der tjekkes ved opstart. (US-029)
- **Ét fælles filter viser brudte regler.** `DomainExceptionFilter` viser en formular igen med det indtastede (`IFormModel`) eller sender brugeren tilbage til siden med fejlen (`[OnDomainError]`, Post/Redirect/Get via TempData). Controllerne har ingen `try/catch`. (US-029)
- **Et projekt kan rettes og skifte fase.** `Update` og `ChangePhase` har samme regler som `Create` og returnerer, hvad der ændrede sig (`ProjectChange`). Logposten gemmer gammel og ny værdi i `Details`, fx "Phase: Planning → Development". Faserne kan skiftes frit, også baglæns, men EndOfSupport er endelig: projektet kan så hverken rettes, skifte fase eller ændre frameworks (`IsClosed`). (US-024)
- **Projekter følger samme adgangsregel som frameworks**: `IProjectRepository` tager altid `organizationId`, og andre organisationers projekter giver 404. Oprettelse logges som `ProjectCreated` med projektet som `subjectId`. (US-008)

## Ordliste

| Domænemodel (dansk) | Kode (engelsk) |
|---|---|
| Organisation | Organization |
| Bruger | User |
| Projekt | Project |
| Release | Release (ikke bygget, B165) |
| Framework | Framework |
| Frameworkversion | FrameworkVersion |
| Krav | Requirement |
| Kontrol | Control (ikke bygget, B165) |
| Kravvurdering | RequirementAssessment (ikke bygget, B165) |
| Evidens | Evidence |
| Arbejdselement | WorkItem |
| Mappingforslag | MappingSuggestion |
| Logpost | ActivityLogEntry |
| Tilsigtet formål | IntendedPurpose |
| Kildesystem | SourceSystem |
| Indbygget / importeret | BuiltIn / Imported |
