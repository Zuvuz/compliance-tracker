Feature: The Overview tabs have their own loaders

  # US-235: a project's Overview and the organisation area's Overview each have a loader of their own, and the project
  # page has no old code left: a tab without a handler is not found.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists

  @US-235 @iso27001-A.8.25 @integration
  Scenario: The organisation area's front page shows its own Overview
    When I switch NIS2 on on the organisation's Overview
    Then NIS2 is "On"

  @US-235 @iso27001-A.8.28 @integration
  Scenario: Another organisation's Overview is not found
    Given "Bo" has created the organisation "Other ApS"
    When "Bo" opens the address "/Projects/Details/{id}" of "Acme Portal"
    Then the page is not found

  @US-235 @iso27001-A.8.28 @integration
  Scenario: An unknown tab is not found, with nothing to fall back on
    When I open the address "/Projects/Details/{id}/overview-old" of "Acme Portal"
    Then the page is not found
