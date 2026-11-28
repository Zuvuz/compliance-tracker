Feature: Scans and Product requirements have their own loaders

  # US-233: the Scans tab and the Product requirements tab each have a loader of their own (the foundation is US-229).
  # They look as before; the old address of the Product requirements tab still leads to it.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists

  @US-233 @iso27001-A.8.28 @integration
  Scenario Outline: Another organisation's tab is not found
    Given "Bo" has created the organisation "Other ApS"
    When "Bo" opens the address "/Projects/Details/{id}/<tab>" of "Acme Portal"
    Then the page is not found

    Examples:
      | tab                  |
      | scans                |
      | product-requirements |

  @US-233 @usability @integration
  Scenario: The old address of the Product requirements tab still leads to it
    When I open the address "/Projects/Details/{id}/user-stories" of "Acme Portal"
    Then I am on the "Product requirements" tab of "Acme Portal"
