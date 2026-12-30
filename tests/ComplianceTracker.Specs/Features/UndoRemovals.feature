Feature: Undo instead of "Are you sure?" for small removals

  # US-174: a small removal (a story's link to a requirement, evidence on a requirement, a measure, evidence on a story)
  # asks nothing first; the message after it offers Undo for 2 minutes. Undo makes the link again the normal way, logged.
  # Big steps keep their confirmation (US-135).

  Background:
    Given an empty database
    And the time is "2026-11-17T09:00:00Z"
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"
    And the project "Acme Portal" has the user story "[US-004] Sign in"
    And the user story "[US-004] Sign in" is linked to the requirement "I.2(d)"

  @US-174 @integration
  Scenario: A removed link to a story can be undone
    When I remove the link between "[US-004] Sign in" and "I.2(d)"
    Then the message says "Removed the link to [US-004] Sign in" and offers Undo
    When I press Undo
    Then the row "I.2(d)" is "Covered"
    And the activity log has "RequirementUnlinked" saying "I.2(d) ↔ [US-004] Sign in"
    And the activity log has "RequirementLinked" saying "I.2(d) ↔ [US-004] Sign in"

  @US-174 @integration
  Scenario: A removed measure can be undone
    Given the risk "Account takeover" exists in "Acme Portal"
    And the risk "Account takeover" has the requirement "I.2(d)" as a measure
    When I remove the measure "I.2(d)" from "Account takeover"
    Then the message says "Removed the measure" and offers Undo
    When I press Undo
    Then the risk "Account takeover" has the measure "I.2(d)" again

  # The evidence's only requirement: taking it off removes the evidence too (US-057 R5), and Undo brings it back
  @US-174 @integration
  Scenario: Evidence removed with its last requirement comes back with Undo
    Given I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    Then the message says "Removed the evidence from the requirement" and offers Undo
    And the removed evidence "Access policy" is still stored
    When I press Undo
    Then the row "I.2(d)" shows the evidence "Access policy"
    And the file of "Access policy" can be downloaded unchanged
    And the activity log has "EvidenceRemoved" saying "I.2(d): Access policy"
    And the activity log has "EvidenceRestored" saying "I.2(d): Access policy"

  @US-174 @integration
  Scenario: Undo pressed twice brings the evidence back once
    Given I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    And I press Undo twice
    Then I see the error "Access policy is already linked to I.2(d)"
    And the evidence "Access policy" has one link, to "I.2(d)"

  # Both requests find the evidence removed; the database's unique index stops the second (UnitOfWork)
  @US-174 @iso27001-A.8.28 @integration
  Scenario: Undo pressed in two tabs at the same moment brings the evidence back once
    Given I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    And I press Undo at the same moment as in another tab
    Then I see the error "The evidence is already linked to the requirement"
    And the evidence "Access policy" has one link, to "I.2(d)"
    And there is exactly one "EvidenceRestored" log entry

  @US-174 @US-228 @integration
  Scenario: Undo on the requirement's page returns to it, also the second time
    Given I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    And I press Undo
    Then I am on the page of "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    And I press Undo
    Then I am on the page of "I.2(d)"
    And the row "I.2(d)" shows the evidence "Access policy"
    And the evidence "Access policy" has one link, to "I.2(d)"

  @US-174 @US-228 @integration
  Scenario: Undo on the Link page returns to it with the same requirement and filter
    Given I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I open the Link page of "Acme Portal" and choose "I.2(d)"
    And I unlink the evidence "Access policy" on the Link page
    Then the message says "Removed the evidence from the requirement" and offers Undo
    And the removed evidence "Access policy" is still stored
    When I press Undo
    Then the Link page still has "I.2(d)" chosen
    And the Link page's filter "all" is chosen
    And the evidence column shows "Access policy" as "linked"

  @US-174 @US-086 @iso27001-A.5.15 @integration
  Scenario: Another organisation cannot bring the evidence back
    Given "Bo" has created the organisation "Beta ApS" with the project "Beta Portal"
    And I am signed in as "Bo"
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Beta Portal" uses "CRA – Regulation (EU) 2024/2847"
    And I am signed in as "Anna"
    And I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    And "Bo" sends my Undo for the project "Beta Portal"
    Then I see the error "Evidence not found"
    And the removed evidence "Access policy" is still stored

  @US-174 @US-086 @iso27001-A.5.15 @integration
  Scenario: Another organisation cannot use the Undo of this project
    Given "Bo" has created the organisation "Beta ApS"
    And I have added the evidence "Access policy" with the file "policy.pdf" to "I.2(d)"
    When I remove the evidence "Access policy" from "I.2(d)"
    And "Bo" sends my Undo for the project "Acme Portal"
    Then the page is not found
    And the removed evidence "Access policy" is still stored

  @US-174 @integration
  Scenario: After 2 minutes the Undo is gone
    When I remove the link between "[US-004] Sign in" and "I.2(d)"
    And the time is "2026-11-17T09:03:00Z"
    And I open the "CRA" sub-tab of "Acme Portal"
    Then no Undo is offered

  @US-174 @integration
  Scenario: A small removal asks nothing first
    When I open the requirement "I.2(d)" from the overview
    Then the form "form.unlink-requirement" asks nothing first
