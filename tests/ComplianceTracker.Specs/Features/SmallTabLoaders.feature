Feature: The small tabs have their own loaders

  # US-230: Activity, Suggestions, the Frameworks tab, NIS2 scope and Security events each have a loader of their own
  # (the foundation is US-229). They look as before; NIS2 scope exists only in the organisation area.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists

  @US-230 @iso27001-A.8.28 @integration
  Scenario: NIS2 scope is not a tab of a project
    When I open the address "/Projects/Details/{id}/nis2-scope" of "Acme Portal"
    Then the page is not found

  @US-230 @iso27001-A.8.28 @integration
  Scenario Outline: Another organisation's small tab is not found
    Given "Bo" has created the organisation "Other ApS"
    When "Bo" opens the address "/Projects/Details/{id}/<tab>" of "Acme Portal"
    Then the page is not found

    Examples:
      | tab             |
      | activity        |
      | suggestions     |
      | frameworks      |
      | security-events |
