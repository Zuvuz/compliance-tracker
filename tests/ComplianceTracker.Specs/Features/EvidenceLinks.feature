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
