Feature: One rule for a project I may change

  # US-236: one module (ProjectAccess) decides whether the member may change a project: the permission first, then the
  # project of the member's organisation, then whether it is open. A closed project says why it cannot be changed.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists

  @US-236 @iso27001-A.5.15 @integration
  Scenario: An archived project cannot be changed, and says why
    Given I archive "Acme Portal"
    When I add the risk "Phishing" to "Acme Portal" with likelihood 3 and impact 4
    Then I see the error "An archived project cannot be changed"

  @US-236 @iso27001-A.5.15 @integration
  Scenario: A project at end of support cannot be changed
    Given "Acme Portal" is in phase "EndOfSupport"
    When I add the risk "Phishing" to "Acme Portal" with likelihood 3 and impact 4
    Then I see the error "A project at end of support cannot be changed"

  @US-236 @iso27001-A.5.15 @integration
  Scenario: An open project can be changed
    When I add the risk "Phishing" to "Acme Portal" with likelihood 3 and impact 4
    Then the register lists 1 risks
