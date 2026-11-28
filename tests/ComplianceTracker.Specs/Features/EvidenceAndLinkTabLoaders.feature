Feature: Evidence and Link have their own loaders

  # US-231: the Evidence tab, one piece of evidence on its own address and the Link page each have a loader of their own
  # (the foundation is US-229). The pages look as before; an unknown piece of evidence, framework or requirement, and
  # another organisation's project, are not found.

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the framework "Security policy" has the active requirements "SP-1 Users must sign in securely" and "SP-2 Backups"
    And the project "Acme Portal" exists
    And "Acme Portal" uses "Security policy" version 1
    And the project "Acme Portal" has the user story "[US-004] Sign in with OpenID Connect"

  @US-231 @iso27001-A.8.28 @integration
  Scenario: Unknown evidence is not found
    When I open the address "/Projects/Details/{id}/evidence/6f1c2a52-4b7e-4d8e-9a51-3c0f2d9e7b10" of "Acme Portal"
    Then the page is not found

  @US-231 @iso27001-A.8.28 @integration
  Scenario: An address that is not a piece of evidence is not found
    When I open the address "/Projects/Details/{id}/evidence/not-a-guid" of "Acme Portal"
    Then the page is not found

  @US-231 @iso27001-A.8.28 @integration
  Scenario: Another organisation's Evidence tab is not found
    Given "Bo" has created the organisation "Other ApS"
    When "Bo" opens the address "/Projects/Details/{id}/evidence" of "Acme Portal"
    Then the page is not found

  @US-231 @iso27001-A.8.25 @integration
  Scenario: The Link page shows the same requirement as before
    Given the AI rates "[US-004] Sign in with OpenID Connect" against "SP-1" with 0.86
    And I have clicked "Suggest mappings" for "Acme Portal"
    When I open the Link page of "Acme Portal" and choose "SP-1"
    Then the product requirements column shows "[US-004] Sign in with OpenID Connect" as "suggested"
    And the Link page still has "SP-1" chosen

  @US-231 @iso27001-A.8.28 @integration
  Scenario: An unknown requirement on the Link page is not found
    When I open the address "/Projects/Details/{id}/link/security-policy/SP-99" of "Acme Portal"
    Then the page is not found

  @US-231 @iso27001-A.8.28 @integration
  Scenario: An unknown framework on the Link page is not found
    When I open the address "/Projects/Details/{id}/link/unknown-framework" of "Acme Portal"
    Then the page is not found
