Feature: Evidence tab

  # US-059: evidence belongs to the project and is added once on the Evidence tab. It is linked to every requirement it
  # proves, and the local AI suggests which ones; a person approves or rejects each suggestion.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"

  @US-059 @iso27001-7.5.3 @integration
  Scenario: Upload evidence once on the Evidence tab
    When I upload the evidence "Access policy 2026" with the file "access-policy.pdf" on the Evidence tab of "Acme Portal"
    Then the Evidence tab lists "Access policy 2026" with its SHA-256

  @US-059 @cra-annex7 @integration
  Scenario: One evidence proves several requirements
    Given the evidence "Access policy 2026" is on the Evidence tab of "Acme Portal"
    When I link "Access policy 2026" to the requirements "I.2(d)" and "I.2(b)"
    And I open the "CRA" sub-tab of "Acme Portal"
    Then the row "I.2(d)" shows the evidence "Access policy 2026"
    And the row "I.2(b)" shows the evidence "Access policy 2026"

  @US-059 @aiact-art14 @integration
  Scenario: The AI suggests which requirements the evidence proves
    Given the AI rates "Access policy 2026" against "I.2(d)" with 0.81
    When I upload the evidence "Access policy 2026" with the file "access-policy.pdf" on the Evidence tab of "Acme Portal"
    Then "Access policy 2026" has the suggestion "I.2(d)" with score "0.81" marked "AI-generated"
    When I open the "CRA" sub-tab of "Acme Portal"
    Then the row "I.2(d)" does not show the evidence "Access policy 2026"

  @US-059 @aiact-art14 @integration
  Scenario: Approving a suggestion links the evidence
    Given "Access policy 2026" has the suggestion "I.2(d)"
    When I approve the evidence suggestion "I.2(d)" for "Access policy 2026"
    And I open the "CRA" sub-tab of "Acme Portal"
    Then the row "I.2(d)" shows the evidence "Access policy 2026"
    And the activity log for "Acme ApS" has "EvidenceLinkApproved" for "Anna" concerning "Acme Portal"

  @US-059 @integration
  Scenario: A rejected suggestion is not made again
    Given "Access policy 2026" has the suggestion "II.1"
    And I reject the evidence suggestion "II.1" for "Access policy 2026" with the reason "NotRelevant"
    When I ask for more evidence suggestions for "Access policy 2026"
    Then "Access policy 2026" has no evidence suggestion "II.1"

  @US-059 @iso27001-A.8.15 @integration
  Scenario: Removing evidence takes it off every requirement
    Given the evidence "Access policy 2026" is linked to "I.2(d)" and "I.2(b)"
    When I remove the evidence "Access policy 2026" on the Evidence tab
    And I open the "CRA" sub-tab of "Acme Portal"
    Then the rows "I.2(d)" and "I.2(b)" no longer show "Access policy 2026"
    And the removed evidence "Access policy 2026" is still stored

  @US-059 @integration
  Scenario: Taking evidence off one requirement keeps it on the others
    Given the evidence "Access policy 2026" is linked to "I.2(d)" and "I.2(b)"
    When I remove the evidence "Access policy 2026" from "I.2(d)"
    Then the row "I.2(b)" shows the evidence "Access policy 2026"
    And the row "I.2(d)" does not show the evidence "Access policy 2026"

  @US-059 @integration
  Scenario: Existing evidence can be picked on the Compliance tab
    Given the evidence "Access policy 2026" is on the Evidence tab of "Acme Portal"
    When I pick the existing evidence "Access policy 2026" for "I.2(d)"
    Then the row "I.2(d)" shows the evidence "Access policy 2026"

  @US-059 @integration
  Scenario: Evidence from US-057 is kept
    Given evidence "PR 42" was added to "I.2(d)" before the Evidence tab existed
    When that database is migrated
    Then evidence "PR 42" is linked to "I.2(d)" by the same person at the same time

  @US-059 @iso27001-A.5.15 @integration
  Scenario: An auditor sees the Evidence tab but cannot change it
    Given the evidence "Access policy 2026" is linked to "I.2(d)" and "I.2(b)"
    And "Bo" has joined "Acme ApS" as "Auditor"
    When "Bo" opens the Evidence tab of "Acme Portal"
    Then "Bo" sees "Access policy 2026" linked to "I.2(d)" and "I.2(b)"
    And there is no "Approve" button
    And there is no "Add evidence" button

  # US-237 R2: a form goes back to the page it was sent from, after it worked and after a broken rule: one piece of
  # evidence's own page (US-154) or the list. Only a removed piece ends on the list, because its page is gone.

  @US-237 @US-154 @integration
  Scenario: A story linked and taken off on the evidence's own page stays on that page, also after Undo
    Given the project "Acme Portal" has the user story "[US-004] Sign in"
    And the evidence "Sign-in tests" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Sign-in tests"
    And I link the story "[US-004] Sign in" to "Sign-in tests" there
    Then I am on the own page of the evidence "Sign-in tests"
    When I take the story off "Sign-in tests" there
    Then I am on the own page of the evidence "Sign-in tests"
    And the message says "Removed Sign-in tests from the story" and offers Undo
    When I press Undo
    Then I am on the own page of the evidence "Sign-in tests"
    And "Sign-in tests" is evidence for the story "[US-004] Sign in" there

  @US-237 @US-154 @integration
  Scenario: A broken rule on the evidence's own page is shown on that page
    Given the evidence "Access policy" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Access policy"
    And I link no requirement to "Access policy" there
    Then I see the error "Choose at least one requirement"
    And I am on the own page of the evidence "Access policy"

  @US-237 @US-221 @aiact-art14 @integration
  Scenario: A suggestion decided on the evidence's own page comes back to that page
    Given "Access policy" has the suggestion "I.2(d)"
    When I open the own page of the evidence "Access policy"
    And I reject the evidence suggestion of "Access policy" there without a reason
    Then I see the error "Choose a reason"
    And I am on the own page of the evidence "Access policy"
    When I click "Approve" on the evidence suggestion of "Access policy" there
    Then I am shown the argument instead
    When I cancel the confirmation
    Then I am on the own page of the evidence "Access policy"
    When I click "Approve" on the evidence suggestion of "Access policy" there
    And I confirm that I have read the argument
    Then I am on the own page of the evidence "Access policy"
    And the evidence "Access policy" proves "I.2(d)"

  @US-237 @integration
  Scenario: A suggestion decided on the list comes back to the list
    Given "Access policy" has the suggestion "I.2(d)"
    When I open the list of evidence
    And I reject the evidence suggestion of "Access policy" there without a reason
    Then I see the error "Choose a reason"
    And I am on the list of evidence
    When I reject the evidence suggestion of "Access policy" there with the reason "NotRelevant"
    Then I am on the list of evidence
    And "Access policy" has no evidence suggestion "I.2(d)"

  @US-237 @integration
  Scenario: Evidence removed on its own page ends on the list
    Given the evidence "Access policy" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Access policy"
    And I remove "Access policy" there
    Then I am on the list of evidence
    And the removed evidence "Access policy" is still stored

  @US-237 @integration
  Scenario: Evidence that could not be removed is still on its own page
    Given the evidence "Access policy" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Access policy"
    And someone archives "Acme Portal" in the meantime
    And I remove "Access policy" there
    Then I see the error "An archived project cannot be changed"
    And I am on the own page of the evidence "Access policy"

  @US-237 @integration
  Scenario: The other actions on the evidence's own page stay on that page too
    Given the project "Acme Portal" has the user story "[US-127] Reporting deadlines"
    And the user story "[US-127] Reporting deadlines" is linked to the requirement "I.2(b)"
    And the AI rates "Access policy" against "[US-127]" with 0.74
    And "Access policy" has the suggestion "I.2(d)"
    When I open the own page of the evidence "Access policy"
    And I send "change-evidence-kind" of "Access policy" there
    Then I am on the own page of the evidence "Access policy"
    When I send "more-evidence-suggestions" of "Access policy" there
    Then I am on the own page of the evidence "Access policy"
    When I reject the evidence suggestion of "Access policy" there with the reason "NotRelevant"
    Then I am on the own page of the evidence "Access policy"
    When I send "undo-rejection" of "Access policy" there
    Then I am on the own page of the evidence "Access policy"
    When I link the requirement "I.2(a)" to "Access policy" there
    Then I am on the own page of the evidence "Access policy"
    When I send "unlink-evidence" of "Access policy" there
    Then I am on the own page of the evidence "Access policy"
    When I send "reject-evidence-story-suggestion" of "Access policy" there
    Then I see the error "Choose a reason"
    And I am on the own page of the evidence "Access policy"
    When I send "approve-evidence-story-suggestion" of "Access policy" there
    Then I am shown the argument instead
    When I cancel the confirmation
    Then I am on the own page of the evidence "Access policy"
    When I send "approve-evidence-story-suggestion" of "Access policy" there
    And I confirm that I have read the argument
    Then I am on the own page of the evidence "Access policy"
    And "Access policy" is evidence for the story "[US-127] Reporting deadlines" there
    When I send "link-directly" of "Access policy" there
    Then I am on the own page of the evidence "Access policy"

  # US-228 R2: a broken rule always shows its message; on the list, because the piece's own page is gone
  @US-237 @US-228 @integration
  Scenario: An action on evidence that someone else has just removed says so
    Given the evidence "Access policy" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Access policy"
    And someone removes the evidence "Access policy" in the meantime
    And I send "change-evidence-kind" of "Access policy" there
    Then I see the error "Evidence not found"
    And I am on the list of evidence
    When I open the own page of the evidence "Access policy"
    Then the page is not found

  @US-237 @US-221 @integration
  Scenario: Cancelling the approval of a suggestion for evidence that is removed goes to the list
    Given "Access policy" has the suggestion "I.2(d)"
    When I open the own page of the evidence "Access policy"
    And someone removes the evidence "Access policy" in the meantime
    And I click "Approve" on the evidence suggestion of "Access policy" there
    Then I am shown the argument instead
    When I cancel the confirmation
    Then I am on the list of evidence

  @US-237 @integration
  Scenario: Evidence added on another piece's own page is shown on the list
    Given the evidence "Access policy" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Access policy"
    And I add the evidence "Backup plan" with the link "https://example.org/backup" there
    Then I am on the list of evidence
    And the page shows the evidence "Backup plan"

  # A refused upload shows its error on the page the form was on
  @US-237 @integration
  Scenario Outline: An upload that is refused on the evidence's own page shows its error on that page
    Given the evidence "Access policy" is on the Evidence tab of "Acme Portal"
    When I open the own page of the evidence "Access policy"
    And I send the form "<form>" with the title "Backup plan" and no file
    Then I see the error "<error>"
    And I am on the own page of the evidence "Access policy"

    Examples:
      | form                | error                      |
      | evidence-upload     | Give a link or a file      |
      | test-results-upload | Choose a test results file |

  @US-237 @US-174 @integration
  Scenario: A story taken off on the list, and its Undo, come back to the list
    Given the project "Acme Portal" has the user story "[US-004] Sign in"
    And the evidence "Sign-in tests" is on the Evidence tab of "Acme Portal"
    When I link the evidence "Sign-in tests" to "[US-004] Sign in"
    And I open the list of evidence
    And I take the story off "Sign-in tests" there
    Then I am on the list of evidence
    When I press Undo
    Then I am on the list of evidence
    And "Sign-in tests" is evidence for the story "[US-004] Sign in" there
