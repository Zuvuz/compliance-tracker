namespace ComplianceTracker.Domain.ActivityLog
{
    // The kinds of actions that are written to the activity log (ISO 27001 A.8.15).
    // Stored as text in the database, so new values never shift existing data.
    public enum ActivityAction
    {
        // An organisation was created; the creator became its Admin (US-001)
        OrganizationCreated,

        // A member signed in or out (US-004). The very first sign-in is not logged,
        // because the user has no organisation yet; OrganizationCreated covers it.
        UserSignedIn,
        UserSignedOut,

        // A framework PDF was uploaded as a new version (US-005).
        // The log entry's SubjectId points at the framework version.
        CatalogImported,

        // A framework version was activated, which locks its requirements (US-007).
        // The log entry's SubjectId points at the framework version.
        CatalogActivated,

        // A project was created (US-008). The log entry's SubjectId points at the project.
        ProjectCreated,

        // A built-in framework was switched on or off for the organisation (US-006).
        // The log entry's SubjectId points at the framework version.
        FrameworkEnabled,
        FrameworkDisabled,

        // A project started using a framework, stopped using it, or moved to another version (US-011).
        // The log entry's SubjectId points at the project; the ProjectFramework rows hold the versions.
        ProjectFrameworkAdded,
        ProjectFrameworkRemoved,
        ProjectFrameworkVersionChanged,

        // A project's details were edited, or it moved to another lifecycle phase (US-024).
        // The log entry's SubjectId points at the project; Details holds the old and new values.
        ProjectUpdated,
        ProjectPhaseChanged,

        // A project was linked to a GitHub repository, or its user stories were read from it (US-018).
        // The log entry's SubjectId points at the project; Details holds the repository or the sync's result.
        // A scheduled sync has no user (UserId is null: the system did it).
        RepositoryConnected,
        WorkItemsSynced,

        // A project's GitHub token was set, replaced or removed (US-031). Details never holds the token.
        AccessTokenChanged,

        // US-030: a project was linked to an Azure DevOps project. SubjectId points at the project; Details holds e.g.
        // "acme/Portal (area Portal\Web)". The token is never logged.
        AzureProjectConnected,

        // A user story was linked to a requirement, or the link was removed (US-021).
        // SubjectId points at the project; Details holds e.g. "SP-1 ↔ [US-004] Sign in".
        RequirementLinked,
        RequirementUnlinked,

        // A requirement was marked as not applicable to a project, or applicable again (US-043).
        // SubjectId points at the project; Details holds the code and the reason.
        RequirementMarkedNotApplicable,
        RequirementMarkedApplicable,

        // The local AI made suggestions for a project, or a person decided one (US-020).
        // SubjectId points at the project; Details holds e.g. "SP-1 ↔ [US-004] Sign in" or the number made.
        MappingsSuggested,
        MappingApproved,
        MappingRejected,

        // An Admin switched sharing of AI feedback on or off, or exported it (US-036). SubjectId is the organisation.
        AiFeedbackSharingChanged,
        AiFeedbackExported,

        // A risk was added to a project's register, changed (incl. accepted, closed, measures) or reviewed (US-042).
        // SubjectId points at the project; Details holds the risk's title and what changed.
        RiskAdded,
        RiskUpdated,
        RiskReviewed,

        // US-049 R7: risks were imported from a file. SubjectId points at the project; Details holds e.g.
        // "Imported 14 risks from risks-2026.csv".
        RisksImported,

        // Members and roles (US-009, US-010). SubjectId points at the member or the invitation.
        MemberRoleChanged,
        InvitationCreated,
        InvitationRevoked,
        InvitationAccepted,

        // US-090: a member was removed by an Admin. SubjectId points at the member; Details holds the name.
        MemberRemoved,

        // Evidence was added to or removed from a requirement of a project (US-057).
        // SubjectId points at the project; Details holds e.g. "I.2(d): PR 42".
        EvidenceAdded,
        EvidenceRemoved,

        // A requirement specification was uploaded to a project as a new version (US-032).
        // SubjectId points at the project; Details holds the file name, the version and what it changed.
        RequirementDocumentUploaded,

        // US-063: a member sent feedback, and the system admin made a GitHub issue of it or dismissed it.
        // SubjectId points at the feedback; Details holds its title, the issue's number or the reason.
        FeedbackSent,
        FeedbackIssueCreated,
        FeedbackDismissed,

        // US-059: evidence was linked to or unlinked from a requirement, the AI suggested links, and a person approved or
        // rejected one. SubjectId points at the project; Details holds e.g. "I.2(d): Access policy 2026".
        EvidenceLinked,
        EvidenceUnlinked,
        EvidenceLinkSuggested,
        EvidenceLinkApproved,
        EvidenceLinkRejected,

        // US-058: the tracker suggested evidence from test results or pull requests, and a person accepted or rejected
        // a suggestion. SubjectId points at the project; Details holds the source and the requirement.
        EvidenceSuggested,
        EvidenceSuggestionAccepted,
        EvidenceSuggestionRejected,

        // US-104: the methods a project uses to describe its requirements changed. SubjectId points at the project;
        // Details holds e.g. "Methods: GitHub user stories → GitHub user stories, Use cases".
        ProjectMethodsChanged,

        // US-025: the support end date was set or moved later. SubjectId points at the project; Details holds e.g.
        // "Support until: 01-11-2031 → 01-11-2032".
        SupportPeriodSet,

        // US-073: a security event of a product on the market (CRA Art. 14). SubjectId points at the project; Details
        // holds the event's title and what happened, e.g. "CVE-2026-1234: Early warning sent, ref. ENISA 4711".
        VulnerabilityRecorded,
        IncidentRecorded,
        SecurityReportSent,
        SecurityFixAvailable,
        SecurityEventClosed,

        // US-026: a project was classified under a regulation. SubjectId points at the project; Details holds e.g.
        // "CRA: Important, class I (Annex III, class I, point 2: a password manager)".
        ProjectClassified,

        // US-110: what was carried over to a requirement whose text changed was checked and is still correct.
        // SubjectId points at the project; Details holds e.g. "A.5.1: still correct after the version change (2 checked)".
        LinkReviewed,

        // US-111: a treatment action of a risk. SubjectId points at the project; Details holds e.g.
        // "Stolen sessions: Short session lifetime (owner Bo Berg, due 01-12-2026)" or "… ↔ #41 Session timeout".
        RiskActionAdded,
        RiskActionLinked,
        RiskActionDone,

        // US-060: the AI suggested that requirements do not apply, and a person accepted or rejected one. SubjectId points
        // at the project; Details holds e.g. "3 not applicable suggested of 20 requirements checked" or "I.2(i): …".
        ApplicabilitySuggested,
        ApplicabilitySuggestionAccepted,
        ApplicabilitySuggestionRejected,

        // US-078: a scan result was imported, or a finding accepted. SubjectId points at the project; Details holds e.g.
        // "Trivy: 3 new, 0 fixed, 3 open (1 critical)" or "CVE-2026-2222 accepted: not reachable in our use".
        ScanImported,
        FindingAccepted,

        // US-079 R7: an SBOM was imported. SubjectId points at the project; Details holds e.g.
        // "CycloneDX 1.6 · 214 components · version 2.1.0 (sbom.cdx.json)".
        SbomImported,

        // US-120 R8: the traceability matrix was downloaded. SubjectId points at the project; Details holds e.g.
        // "Excel for Auditor: CRA".
        ReportDownloaded,

        // US-055 R5: the activity log was exported. SubjectId is the organisation (or the project); Details holds e.g.
        // "CSV, 14-08-2026 – 12-11-2026, all projects (312 entries)".
        ActivityLogExported,

        // US-134 R5: an audit was recorded, or one of its findings closed. SubjectId points at the project (or the
        // organisation area); Details holds e.g. "External audit of ISO/IEC 27001:2022 by Bureau Veritas on 12-10-2026:
        // Passed; certificate DK-1234 to 30-06-2027" or "Access reviews not documented: reviews now monthly".
        AuditRecorded,
        AuditFindingClosed,

        // US-076 R5: an audit package was made. SubjectId points at the project; Details holds its title and SHA-256.
        AuditPackageCreated,

        // US-095 R6: a member downloaded their own data, or an Admin erased a removed member's. SubjectId is the member;
        // Details never holds the personal data itself (only the pseudonym after an erasure).
        PersonalDataExported,
        PersonalDataErased,

        // US-038 R9: the AI checked a piece of evidence against a requirement, or a person confirmed or overruled it.
        // SubjectId points at the project; Details holds e.g. "I.2(d): MFA config – Partly covers (AI, qwen2.5:3b)".
        EvidenceChecked,
        EvidenceCheckDecided,

        // US-112: the AI agent drafted risks for a project, or a person discarded a draft (accepting logs RiskAdded).
        // SubjectId points at the project; Details holds e.g. "4 drafts (qwen2.5:7b, risk-drafts-v1)".
        RisksDrafted,
        RiskDraftDiscarded,

        // US-130 R4: a project was left out of (or taken back into) AI improvement. SubjectId points at the project.
        ProjectAiSharingChanged,

        // US-127: a security event was upgraded to reportable, or a vulnerability that is not exploited was disclosed.
        // SubjectId points at the project.
        SecurityEventUpgraded,
        SecurityEventDisclosed,

        // US-128: the tracker suggested a security event (from a scan or an exploited-vulnerability list), and a person
        // recorded or dismissed it. SubjectId points at the project.
        SecurityEventSuggested,
        SecurityEventSuggestionAccepted,
        SecurityEventSuggestionDismissed,

        // US-122: an upload token for a build pipeline was created or revoked. SubjectId points at the project; Details
        // holds the token's name, never the token. Its uploads are logged as ScanImported by the system.
        ScanUploadTokenCreated,
        ScanUploadTokenRevoked,

        // US-123 R7: the system owner exported the organisation's shared AI decisions as training data. SubjectId points
        // at the organisation; Details holds how many and the period. Written by the system, without a user.
        TrainingDataExported,

        // US-135: an action that needs a second person's approval was asked for, approved, rejected, withdrawn by the
        // person who asked, cancelled because its subject changed, or expired after 7 days. SubjectId points at the
        // project; Details holds what the action does.
        ApprovalRequested,
        ApprovalGiven,
        ApprovalRejected,
        ApprovalWithdrawn,
        ApprovalCancelled,
        ApprovalExpired,

        // US-136: the organisation's documents (policies, procedures, risk tables): uploaded or a new version, reviewed,
        // linked to or unlinked from a requirement, and removed. SubjectId points at the organisation.
        OrganisationDocumentUploaded,
        OrganisationDocumentReviewed,
        OrganisationDocumentLinked,
        OrganisationDocumentUnlinked,
        OrganisationDocumentRemoved,

        // US-050: a report was locked as PDF with its SHA-256 fingerprint. SubjectId points at the project.
        ReportLocked,

        // US-132: signatures on a locked report were asked for, a member signed it in a role, and the report was sealed
        // with the organisation's certificate. The seal certificate was uploaded or removed, and a member was marked as
        // signing for the management. SubjectId points at the project (or the organisation for the seal and members).
        ReportSignatureRequested,
        ReportSigned,
        ReportSealed,
        SealUploaded,
        SealRemoved,
        MemberSignsForManagementChanged,

        // US-142: the NIS2 scope check was done (Details holds the result and the reason), and the organisation's
        // country was changed. SubjectId points at the organisation.
        Nis2ScopeChecked,
        OrganisationCountryChanged,

        // US-080: the Admin chose the organisation's industry (Details: the industry and whether the products use AI)
        IndustryProfileChosen,

        // US-136 R2: the AI suggested requirements for one of the organisation's documents, and a person approved or
        // rejected a suggestion. SubjectId points at the organisation.
        DocumentLinkSuggested,
        DocumentLinkApproved,
        DocumentLinkRejected,

        // US-137: an EU act was imported from EUR-Lex (Details: the CELEX number and what was found), and a draft's
        // completeness check was shown for approval (Details: its summary). SubjectId points at the framework version.
        FrameworkImportedFromEurLex,
        FrameworkCompletenessChecked,

        // #52: an uploaded framework was renamed (Details: old → new name and test tags) or removed. SubjectId points at the
        // framework.
        FrameworkRenamed,
        FrameworkRemoved,

        // US-146: evidence was linked to or unlinked from a user story (by hand or by approving an AI suggestion), the AI
        // suggested stories for a piece of evidence, and a suggestion was rejected. SubjectId points at the project.
        EvidenceLinkedToStory,
        EvidenceUnlinkedFromStory,
        EvidenceStorySuggested,
        EvidenceStorySuggestionRejected,

        // US-106: a person asked the AI about one requirement; the AI drafted a story; a person accepted or discarded the
        // draft; the accepted draft's issue came in and was linked; the AI suggested measures for a risk and one was
        // approved or rejected. SubjectId points at the project.
        RequirementSuggestionsAsked,
        StoryDraftWritten,
        StoryDraftAccepted,
        StoryDraftDiscarded,
        StoryDraftLinked,
        RiskMeasuresSuggested,
        RiskMeasureSuggestionApproved,
        RiskMeasureSuggestionRejected,

        // US-119 R5: a gap on the Suggestions tab was dismissed with a reason. SubjectId points at the project.
        GapDismissed,

        // US-145 R6: a person took back a rejection of an AI suggestion; the pair can be suggested again
        SuggestionRejectionUndone,

        // US-155: the AI marked requirements as needing action, and a person confirmed ("Create story") or dismissed
        // ("Not needed") a mark. SubjectId points at the project; Details holds e.g. "3 need action and 1 do not apply,
        // of 20 requirements checked (model, needs-action-v1)" or "I.2(d): …".
        NeedsActionSuggested,
        NeedsActionConfirmed,
        NeedsActionDismissed,

        // US-156: the tracker assessed again what needs action after the product changed (by the system). Details holds
        // what started it and the result, e.g. "intended purpose changed: 2 need action, 0 do not apply (model, version)".
        NeedsActionReassessed,

        // US-176: mistakes taken back. SubjectId points at the project; Details holds the item and the reason, e.g.
        // "Typo risk: Created by mistake".
        RiskWithdrawn,
        RiskReopened,
        RiskActionRemoved,
        RiskActionUnlinked,
        FindingAcceptanceUndone,
        SecurityEventRecordedInError,

        // US-189: a NIS2 gap question was answered. SubjectId points at the organisation; Details holds the requirement and
        // the maturity, e.g. "Art. 21(2)(d): 1 – Ad hoc".
        GapQuestionAnswered,

        // US-191: the organisation's suppliers. SubjectId points at the supplier; Details holds its name, and for evidence
        // the title and end date, e.g. "Hosting ApS: ISO/IEC 27001 certificate, valid until 01-06-2027".
        SupplierAdded,
        SupplierEvidenceAdded,
        SupplierRemoved,

        // US-207 R6: a supplier's company details or contact persons changed. SubjectId points at the supplier; Details
        // names what changed and the person, never the e-mail address or the phone number.
        SupplierDetailsChanged,
        SupplierContactAdded,
        SupplierContactChanged,
        SupplierContactRemoved,

        // US-047: a lifecycle checklist item ticked, unticked, turned off or on. SubjectId points at the project; Details
        // holds the item, its regulation and what happened, e.g. "Threat model made (CRA Art. 13(3)): done".
        ChecklistItemChanged,

        // US-047 R5: a phase change made while checklist items were missing; Details lists them
        PhaseChangedWithItemsMissing,

        // US-192: the organisation's own checklist items. SubjectId points at the organisation; Details holds the phase, the
        // text and the source, e.g. "Design: Architecture review held (Own policy)".
        OrganisationChecklistItemAdded,
        OrganisationChecklistItemChanged,
        OrganisationChecklistItemRemoved,

        // US-195 R3: the organisation's default review dates changed; Details holds the months, e.g. "Evidence 12, documents 12, ..."
        ReviewDefaultsChanged,

        // US-182: an external auditor's read-only access to one project. SubjectId points at the project; Details holds the
        // e-mail and the period, or for "used" the page or file opened, e.g. "downloaded Access policy.pdf".
        AuditorAccessGranted,
        AuditorAccessUsed,
        AuditorAccessRevoked,

        // US-184: the organisation's way out. Details holds the export's SHA-256, or the day the data is deleted.
        OrganisationExported,
        OrganisationClosingStarted,
        OrganisationClosingUndone,
        OrganisationClosed,

        // US-193: the AI's checklist items for a framework the organisation uploaded. SubjectId points at the organisation.
        ChecklistItemsSuggested,
        ChecklistSuggestionRejected,

        // US-165: a person set the residual risk after the measures. SubjectId points at the project; Details holds the
        // risk and the old and new residual, e.g. "Account takeover: Residual risk: – → 2 × 3 (Medium)".
        RiskResidualSet,

        // US-196 R5: an Admin changed the last day of an external member's access. SubjectId points at the member.
        MemberAccessChanged,

        // US-027 R4: an Admin changed the organisation's name, sector or size. SubjectId points at the organisation;
        // Details holds the old and new values, e.g. "Size: Small → Medium".
        OrganizationUpdated,

        // US-028 R6: a project was archived or restored. SubjectId points at the project.
        ProjectArchived,
        ProjectRestored,

        // US-177: an upload made by mistake was withdrawn. SubjectId points at the project; Details holds what and why.
        ScanWithdrawn,
        SbomWithdrawn,
        TestResultsWithdrawn,
        RequirementDocumentVersionWithdrawn,

        // #52: test results were uploaded, whatever they led to. SubjectId points at the project; Details holds the file and
        // what it led to (passed, suggested, already suggested, unknown tags).
        TestResultsUploaded,

        // US-204 R2: a person changed whether a piece of evidence is documentation or proof. SubjectId points at the
        // project; Details holds the evidence and the change, e.g. "Incident report: Documentation → Proof".
        EvidenceKindChanged,

        // US-204 R5, R8: a person marked a requirement "documentation is enough", or removed the mark, with a reason.
        // SubjectId points at the project; Details holds the requirement, the decision and the reason.
        DocumentationEnoughDecided,

        // US-108: the AI drafted work for a regulation's gaps, and a person created or discarded such a draft. SubjectId points
        // at the project; Details holds the form, the counts or the draft's title.
        GapDraftsMade,
        GapDraftAccepted,
        GapDraftDiscarded,

        // US-109: the Definition of Done changed (Details holds the old and new criteria and the version), a manual criterion
        // was ticked or unticked, and a use case or a requirement was marked Done. SubjectId points at the project.
        DefinitionOfDoneChanged,
        DoneCriterionTicked,
        WorkItemMarkedDone,

        // US-160 R6: a monitoring alert was refused (too large or not a known shape); Details never holds its content
        SecurityAlertRefused,

        // US-206 R4: an approved cross-mapping was limited to chosen projects, or opened to all again. SubjectId points at
        // the organisation; Details holds the match and the projects, e.g. "CRA I.2(d) ↔ ISO A.8.5: Compliance Tracker".
        MappingProjectsChanged,

        // US-115 R2: a person changed where a requirement the organisation follows is met (organisation-wide, or carried out
        // in the projects), with a reason. SubjectId points at the organisation area; Details holds the requirement and why.
        RequirementScopeChanged,

        // US-040 R9: the AI drafted the management report's texts (Details names the model and the parts), and a person
        // accepted or edited one. Locking the report is ReportLocked (US-050). SubjectId points at the project.
        ReportDrafted,
        ReportTextChanged,

        // US-208: the ISMS scope was described or changed, a project was put inside or outside it (Details names the fields or
        // the project and the reason), the scope was approved as a new version, or an interested party was added, changed or
        // removed. SubjectId points at the organisation.
        IsmsScopeChanged,
        IsmsScopeApproved,
        InterestedPartyChanged,

        // US-214: an asset was added, changed, removed or imported (Details names the asset and what changed, not the values),
        // or the classification scheme got other levels (Details lists them, lowest first). SubjectId points at the organisation.
        AssetChanged,
        ClassificationSchemeChanged,

        // US-212: a nonconformity was raised, analysed, got a corrective action, had its action done or checked (effective
        // closes it, not effective opens it again), or was opened again. SubjectId points at the organisation.
        NonconformityChanged,

        // US-209: an objective was added, changed or removed, or a person entered a measurement (Details names the objective
        // and the value). The tracker's own measurements are not logged; they are kept with the objective. SubjectId points
        // at the organisation.
        ObjectiveChanged,

        // US-211: the internal audit programme got its cycle, a control owner, a planned audit (with the reason when the
        // auditor owns a control in it), or a planned audit was removed or linked to its recorded audit. SubjectId points at
        // the organisation.
        AuditProgrammeChanged,

        // US-213: a competence or a person without a user was added or removed, or a training was recorded (CompetenceChanged);
        // a member confirmed they read the current version of a policy (PolicyConfirmed). SubjectId points at the organisation.
        CompetenceChanged,
        PolicyConfirmed,

        // US-215: a task in the yearly plan was added (by hand or from the starting plan), removed, or done (Details names the
        // day, the evidence file and the next deadline). SubjectId points at the organisation.
        RecurringTaskChanged,

        // US-210: a management review was planned or changed, held (its inputs kept), got a decision, had its minutes locked,
        // or an action was done. SubjectId points at the organisation.
        ManagementReviewChanged,

        // US-217 R7: the organisation admin changed the roles that approve accepting High and Critical risks (Details has the
        // old and new roles). SubjectId points at the organisation.
        RiskApproverRolesChanged,

        // US-219 R7: the organisation admin turned the access log on (Details has the start date and the retention period),
        // changed its retention period, or turned it off. SubjectId points at the organisation.
        AccessLogTurnedOn,
        AccessLogTurnedOff,

        // US-219 R6: visits older than the retention period were deleted (Details has the count). Logged by the system.
        AccessLogCleanedUp,

        // US-174: Undo brought back evidence that was removed with its last link, linked to the same requirement.
        // SubjectId points at the project; Details holds e.g. "I.2(d): PR 42".
        EvidenceRestored
    }
}
