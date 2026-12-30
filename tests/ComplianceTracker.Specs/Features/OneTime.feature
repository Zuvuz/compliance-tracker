Feature: One time in the whole tracker

  # US-247: the installation has one time zone, Europe/Copenhagen unless it is set up differently.
  # "the time is" is in UTC as in the other features; "Danish time" is what the user types and reads.
  # Expected times are written out, never calculated with the machine's zone.

  Background:
    Given an empty database
    And the time is "2026-10-01T09:00:00Z"
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "Acme Portal" is released with support until "2031-11-01"

  @US-247 @cra-Art.14 @integration
  Scenario: A time typed in Danish time gives the right deadline
    Given the time is "2026-12-30T09:05:00Z"
    When I type that I became aware of the exploited vulnerability "CVE-2026-1234" in "Acme Portal" at "30-12-2026 10:00"
    Then the "Early warning" for "CVE-2026-1234" is shown as due "31-12-2026 10:00"
    And the "Early warning" for "CVE-2026-1234" is stored as due "2026-12-31T09:00:00Z"

  # The stored time is checked, because a time typed and shown in the same wrong zone looks right on the page
  @US-247 @cra-Art.14 @integration
  Scenario: The deadline is counted from the Danish time when it is typed hours later
    Given the time is "2026-12-30T13:00:00Z"
    When I type that I became aware of the exploited vulnerability "CVE-2026-1234" in "Acme Portal" at "30-12-2026 10:00"
    Then the "Early warning" for "CVE-2026-1234" is stored as due "2026-12-31T09:00:00Z"

  @US-247 @iso27001-A.8.17 @integration
  Scenario: The installation can use another time zone
    Given the installation's time zone is "Pacific/Auckland"
    And the time is "2026-12-30T09:05:00Z"
    When I type that I became aware of the exploited vulnerability "CVE-2026-1234" in "Acme Portal" at "30-12-2026 22:00"
    Then the "Early warning" for "CVE-2026-1234" is stored as due "2026-12-31T09:00:00Z"
