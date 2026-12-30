namespace ComplianceTracker.Domain.ActivityLog
{
    // US-101: the actions in groups a person looks for, so a filter shows ten groups instead of every action
    public enum ActivityGroup
    {
        SignIn,
        Members,
        Organisation,
        Frameworks,
        Projects,
        WorkItems,
        Requirements,
        Evidence,
        Risks,
        Ai,

        // US-073
        SecurityEvents
    }

    public static class ActivityGroups
    {
        // Every action belongs to exactly one group; a new action without a group stops the build (no default)
        public static ActivityGroup Of(ActivityAction action) => action switch
        {
            ActivityAction.UserSignedIn or ActivityAction.UserSignedOut => ActivityGroup.SignIn,
            ActivityAction.MemberRoleChanged or ActivityAction.InvitationCreated or ActivityAction.InvitationRevoked
                or ActivityAction.InvitationAccepted or ActivityAction.MemberRemoved
                or ActivityAction.PersonalDataExported or ActivityAction.PersonalDataErased
                or ActivityAction.MemberSignsForManagementChanged or ActivityAction.MemberAccessChanged // US-196
                or ActivityAction.AuditorAccessGranted or ActivityAction.AuditorAccessUsed or ActivityAction.AuditorAccessRevoked => ActivityGroup.Members, // US-182
            ActivityAction.OrganizationCreated or ActivityAction.OrganizationUpdated or ActivityAction.FeedbackSent or ActivityAction.FeedbackIssueCreated
                or ActivityAction.FeedbackDismissed
                or ActivityAction.SealUploaded or ActivityAction.SealRemoved
                or ActivityAction.Nis2ScopeChecked or ActivityAction.OrganisationCountryChanged
                or ActivityAction.GapQuestionAnswered // US-189
                or ActivityAction.OrganisationChecklistItemAdded or ActivityAction.OrganisationChecklistItemChanged or ActivityAction.OrganisationChecklistItemRemoved // US-192
                or ActivityAction.ReviewDefaultsChanged // US-195
                or ActivityAction.OrganisationExported or ActivityAction.OrganisationClosingStarted or ActivityAction.OrganisationClosingUndone
                or ActivityAction.OrganisationClosed // US-184
                or ActivityAction.ChecklistItemsSuggested or ActivityAction.ChecklistSuggestionRejected // US-193
                or ActivityAction.SupplierAdded or ActivityAction.SupplierEvidenceAdded or ActivityAction.SupplierRemoved // US-191
                or ActivityAction.SupplierDetailsChanged or ActivityAction.SupplierContactAdded or ActivityAction.SupplierContactChanged
                or ActivityAction.SupplierContactRemoved // US-207
                or ActivityAction.IsmsScopeChanged or ActivityAction.IsmsScopeApproved or ActivityAction.InterestedPartyChanged // US-208
                or ActivityAction.AssetChanged or ActivityAction.ClassificationSchemeChanged // US-214
                or ActivityAction.NonconformityChanged // US-212
                or ActivityAction.ObjectiveChanged // US-209
                or ActivityAction.AuditProgrammeChanged // US-211
                or ActivityAction.CompetenceChanged or ActivityAction.PolicyConfirmed // US-213
                or ActivityAction.RecurringTaskChanged // US-215
                or ActivityAction.ManagementReviewChanged // US-210
                or ActivityAction.RiskApproverRolesChanged // US-217
                or ActivityAction.AccessLogTurnedOn or ActivityAction.AccessLogTurnedOff or ActivityAction.AccessLogCleanedUp // US-219
                or ActivityAction.IndustryProfileChosen => ActivityGroup.Organisation,
            ActivityAction.CatalogImported or ActivityAction.CatalogActivated or ActivityAction.FrameworkEnabled
                or ActivityAction.FrameworkDisabled
                or ActivityAction.FrameworkImportedFromEurLex or ActivityAction.FrameworkCompletenessChecked
                or ActivityAction.FrameworkRenamed or ActivityAction.FrameworkRemoved => ActivityGroup.Frameworks,
            ActivityAction.EvidenceLinkedToStory or ActivityAction.EvidenceUnlinkedFromStory or ActivityAction.EvidenceStorySuggested
                or ActivityAction.EvidenceStorySuggestionRejected => ActivityGroup.Evidence,
            ActivityAction.RequirementSuggestionsAsked or ActivityAction.StoryDraftWritten or ActivityAction.StoryDraftAccepted
                or ActivityAction.StoryDraftDiscarded or ActivityAction.StoryDraftLinked
                or ActivityAction.GapDraftsMade or ActivityAction.GapDraftAccepted or ActivityAction.GapDraftDiscarded
                or ActivityAction.DefinitionOfDoneChanged or ActivityAction.DoneCriterionTicked or ActivityAction.WorkItemMarkedDone or ActivityAction.GapDismissed
                or ActivityAction.SuggestionRejectionUndone => ActivityGroup.Ai,
            ActivityAction.RiskMeasuresSuggested or ActivityAction.RiskMeasureSuggestionApproved
                or ActivityAction.RiskMeasureSuggestionRejected => ActivityGroup.Risks,
            ActivityAction.ProjectCreated or ActivityAction.ProjectUpdated or ActivityAction.ProjectArchived or ActivityAction.ProjectRestored
                or ActivityAction.ScanWithdrawn or ActivityAction.SbomWithdrawn or ActivityAction.TestResultsWithdrawn
                or ActivityAction.RequirementDocumentVersionWithdrawn or ActivityAction.ProjectPhaseChanged or ActivityAction.ChecklistItemChanged or ActivityAction.PhaseChangedWithItemsMissing
                or ActivityAction.SupportPeriodSet
                or ActivityAction.ProjectClassified
                or ActivityAction.ProjectFrameworkAdded or ActivityAction.ProjectFrameworkRemoved
                or ActivityAction.ProjectFrameworkVersionChanged or ActivityAction.ProjectMethodsChanged
                or ActivityAction.ApprovalRequested or ActivityAction.ApprovalGiven or ActivityAction.ApprovalRejected
                or ActivityAction.ApprovalWithdrawn or ActivityAction.ApprovalCancelled or ActivityAction.ApprovalExpired
                or ActivityAction.ReportLocked or ActivityAction.ReportDrafted or ActivityAction.ReportTextChanged or ActivityAction.ReportSignatureRequested or ActivityAction.ReportSigned
                or ActivityAction.ReportSealed => ActivityGroup.Projects,
            ActivityAction.RepositoryConnected or ActivityAction.WorkItemsSynced or ActivityAction.AccessTokenChanged
                or ActivityAction.AzureProjectConnected // US-030
                or ActivityAction.RequirementDocumentUploaded => ActivityGroup.WorkItems,
            ActivityAction.RequirementLinked or ActivityAction.RequirementUnlinked or ActivityAction.RequirementMarkedNotApplicable
                or ActivityAction.RequirementMarkedApplicable or ActivityAction.LinkReviewed or ActivityAction.ReportDownloaded or ActivityAction.ActivityLogExported or ActivityAction.ApplicabilitySuggested
                or ActivityAction.ApplicabilitySuggestionAccepted or ActivityAction.ApplicabilitySuggestionRejected
                or ActivityAction.NeedsActionSuggested or ActivityAction.NeedsActionConfirmed or ActivityAction.NeedsActionDismissed
                or ActivityAction.NeedsActionReassessed or ActivityAction.DocumentationEnoughDecided
                or ActivityAction.RequirementScopeChanged => ActivityGroup.Requirements,
            ActivityAction.AuditRecorded or ActivityAction.AuditFindingClosed or ActivityAction.AuditPackageCreated => ActivityGroup.Evidence, // US-134, US-076
            ActivityAction.EvidenceChecked or ActivityAction.EvidenceCheckDecided => ActivityGroup.Ai, // US-038
            ActivityAction.RisksDrafted or ActivityAction.RiskDraftDiscarded => ActivityGroup.Risks, // US-112
            ActivityAction.EvidenceAdded or ActivityAction.EvidenceRemoved or ActivityAction.EvidenceRestored or ActivityAction.EvidenceLinked
                or ActivityAction.EvidenceUnlinked or ActivityAction.EvidenceLinkSuggested or ActivityAction.EvidenceLinkApproved
                or ActivityAction.EvidenceLinkRejected or ActivityAction.EvidenceSuggested or ActivityAction.TestResultsUploaded or ActivityAction.EvidenceSuggestionAccepted
                or ActivityAction.EvidenceSuggestionRejected or ActivityAction.EvidenceKindChanged
                or ActivityAction.OrganisationDocumentUploaded or ActivityAction.OrganisationDocumentReviewed
                or ActivityAction.OrganisationDocumentLinked or ActivityAction.OrganisationDocumentUnlinked
                or ActivityAction.OrganisationDocumentRemoved
                or ActivityAction.DocumentLinkSuggested or ActivityAction.DocumentLinkApproved
                or ActivityAction.DocumentLinkRejected => ActivityGroup.Evidence,
            ActivityAction.RiskAdded or ActivityAction.RiskUpdated or ActivityAction.RiskReviewed or ActivityAction.RisksImported
                or ActivityAction.RiskResidualSet // US-165
                or ActivityAction.RiskActionAdded or ActivityAction.RiskActionLinked or ActivityAction.RiskActionDone
                or ActivityAction.RiskWithdrawn or ActivityAction.RiskReopened or ActivityAction.RiskActionRemoved or ActivityAction.RiskActionUnlinked => ActivityGroup.Risks,
            ActivityAction.VulnerabilityRecorded or ActivityAction.IncidentRecorded or ActivityAction.SecurityReportSent
                or ActivityAction.SecurityFixAvailable or ActivityAction.SecurityEventClosed or ActivityAction.SecurityEventRecordedInError
                or ActivityAction.SecurityEventUpgraded or ActivityAction.SecurityEventDisclosed
                or ActivityAction.SecurityEventSuggested or ActivityAction.SecurityAlertRefused or ActivityAction.SecurityEventSuggestionAccepted
                or ActivityAction.SecurityEventSuggestionDismissed
                or ActivityAction.ScanImported or ActivityAction.FindingAccepted or ActivityAction.FindingAcceptanceUndone or ActivityAction.SbomImported
                or ActivityAction.ScanUploadTokenCreated or ActivityAction.ScanUploadTokenRevoked => ActivityGroup.SecurityEvents,
            ActivityAction.MappingsSuggested or ActivityAction.MappingApproved or ActivityAction.MappingProjectsChanged or ActivityAction.MappingRejected
                or ActivityAction.AiFeedbackSharingChanged or ActivityAction.ProjectAiSharingChanged or ActivityAction.AiFeedbackExported
                or ActivityAction.TrainingDataExported => ActivityGroup.Ai,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "The action has no group; add it in ActivityGroups.Of")
        };

        public static IReadOnlyList<ActivityAction> ActionsIn(ActivityGroup group)
            => Enum.GetValues<ActivityAction>().Where(a => Of(a) == group).ToList();

        public static string Title(ActivityGroup group) => group switch
        {
            ActivityGroup.SignIn => "Sign-in",
            ActivityGroup.Members => "Members",
            ActivityGroup.Organisation => "Organisation",
            ActivityGroup.Frameworks => "Frameworks",
            ActivityGroup.Projects => "Projects",
            ActivityGroup.WorkItems => "User stories and documents",
            ActivityGroup.Requirements => "Requirements and links",
            ActivityGroup.Evidence => "Evidence",
            ActivityGroup.Risks => "Risks",
            ActivityGroup.SecurityEvents => "Security events",
            _ => "AI"
        };
    }
}
