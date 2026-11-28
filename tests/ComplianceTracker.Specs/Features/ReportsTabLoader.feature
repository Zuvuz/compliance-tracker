Feature: The Reports tab has its own loader

  # US-234: the Reports tab has a loader of its own (the foundation is US-229). It looks as before; the audit package's
  # check runs only when asked for, and another organisation's project is not found.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"

  @US-234 @iso27001-A.8.25 @integration
  Scenario: The audit package is checked when the member asks
    When I check the audit package of "Acme Portal"
    Then the check is not ready

  @US-234 @iso27001-A.8.28 @integration
  Scenario: Another organisation's Reports tab is not found
    Given "Bo" has created the organisation "Other ApS"
    When "Bo" opens the address "/Projects/Details/{id}/reports" of "Acme Portal"
    Then the page is not found
