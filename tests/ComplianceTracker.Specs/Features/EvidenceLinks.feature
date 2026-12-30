Feature: Linking evidence to a requirement has one home

  # US-240: one module (ProjectEvidenceLinks) links, unlinks and removes a project's evidence for every tab and every AI
  # flow. R2: a link made by hand replaces the AI's pending suggestion for the same evidence and requirement, from every
  # path, not only the Evidence tab.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"

  @US-240 @iso27001-A.8.28 @integration
  Scenario: Linking by hand on the requirement page replaces the AI's pending suggestion
    Given "Access policy" has the suggestion "I.2(d)"
    When I pick the existing evidence "Access policy" for "I.2(d)"
    Then the row "I.2(d)" shows the evidence "Access policy"
    And the activity log has "EvidenceLinked" saying "I.2(d): Access policy"
    And "Access policy" has no evidence suggestion "I.2(d)"

  @US-240 @US-169 @iso27001-A.8.28 @integration
  Scenario: Evidence that goes with its last link leaves no suggestion in the inbox
    Given "Access policy" has the suggestion "I.2(b)"
    When I pick the existing evidence "Access policy" for "I.2(d)"
    And I open the inbox "To review"
    Then "To review" lists "AI evidence suggestion" for "Acme Portal"
    When I remove the evidence "Access policy" from "I.2(d)"
    Then the removed evidence "Access policy" is still stored
    When I open the inbox "To review"
    Then "To review" says that nothing waits
