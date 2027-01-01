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

  @US-247 @cra-Art.14 @integration
  Scenario: A time in the future is still refused
    Given the time is "2026-12-30T09:05:00Z"
    When I type that I became aware of the exploited vulnerability "CVE-2026-1234" in "Acme Portal" at "30-12-2026 10:10"
    Then I see the error "The time you became aware of it cannot be in the future"

  @US-247 @cra-Art.14 @integration
  Scenario Outline: A deadline is 24 hours, also when the clock changes
    Given the time is "<now>"
    When I type that I became aware of the exploited vulnerability "CVE-2026-1234" in "Acme Portal" at "<aware>"
    Then the "Early warning" for "CVE-2026-1234" is shown as due "<due>"

    Examples:
      | now                  | aware            | due              |
      | 2026-10-24T18:05:00Z | 24-10-2026 20:00 | 25-10-2026 19:00 |
      | 2027-03-27T19:05:00Z | 27-03-2027 20:00 | 28-03-2027 21:00 |
      | 2027-07-01T08:05:00Z | 01-07-2027 10:00 | 02-07-2027 10:00 |

  # 02:30 is 00:30Z the first time and 01:30Z the second
  @US-247 @cra-Art.14 @integration
  Scenario: A time that occurs twice counts as the first
    Given the time is "2026-10-25T08:00:00Z"
    When I type that I became aware of the exploited vulnerability "CVE-2026-1234" in "Acme Portal" at "25-10-2026 02:30"
    Then the "Early warning" for "CVE-2026-1234" is stored as due "2026-10-26T00:30:00Z"

  # Each of the tab's six forms. Year 0001 may be refused or accepted, but is never a server error
  @US-247 @cra-Art.14 @integration
  Scenario Outline: A time that the clock skips is refused with an explanation
    Given the time is "2027-03-28T08:00:00Z"
    And the exploited-vulnerability list "KEV" is switched on
    And "Acme Portal" has an open high finding "CVE-2027-0003" from "Trivy"
    And "CVE-2027-0003" is added to the list "KEV"
    And I have recorded the actively exploited vulnerability "CVE-2027-0001" for "Acme Portal", aware since "2027-03-27T20:00:00Z"
    And I have recorded the vulnerability "CVE-2027-0002", not exploited, for "Acme Portal", aware since "2027-03-27T20:00:00Z"
    When I mark the fix for "CVE-2027-0002" as available
    And I type "28-03-2027 02:30" as the time in the form with the field "<field>"
    Then I see the error "The time 28-03-2027 02:30 does not exist, because the clock goes forward then. Give a time before or after the change"
    When I type "01-01-0001 00:00" as the time in the form with the field "<field>"
    Then the Security events tab is shown

    Examples:
      | field                   |
      | awareAt                 |
      | awareAt of a suggestion |
      | sentAt                  |
      | fixAvailableAt          |
      | disclosedAt             |
      | reportableAt            |

  @US-247 @cra-Art.14 @integration
  Scenario: An empty time is never a server error
    Given the time is "2027-03-28T08:00:00Z"
    And the exploited-vulnerability list "KEV" is switched on
    And "Acme Portal" has an open high finding "CVE-2027-0003" from "Trivy"
    And "CVE-2027-0003" is added to the list "KEV"
    And I have recorded the actively exploited vulnerability "CVE-2027-0001" for "Acme Portal", aware since "2027-03-27T20:00:00Z"
    And I have recorded the vulnerability "CVE-2027-0002", not exploited, for "Acme Portal", aware since "2027-03-27T20:00:00Z"
    When I mark the fix for "CVE-2027-0002" as available
    And I type "" as the time in the form with the field "awareAt"
    Then the Security events tab is shown
    When I type "" as the time in the form with the field "sentAt"
    Then the Security events tab is shown
    When I type "" as the time in the form with the field "fixAvailableAt"
    Then the Security events tab is shown
    When I type "" as the time in the form with the field "disclosedAt"
    Then the Security events tab is shown
    When I type "" as the time in the form with the field "reportableAt"
    Then the Security events tab is shown
    When I type "" as the time in the form with the field "awareAt of a suggestion"
    Then the Security events tab is shown

  @US-247 @iso27001-A.8.15 @integration
  Scenario: The activity log is exported for Danish days
    Given the time is "2026-11-12T23:30:00Z"
    When I export the activity log as "csv"
    Then the export is a CSV file named "activity-log-2026-08-15-to-2026-11-13.csv"

  @US-247 @iso27001-A.8.15 @integration
  Scenario: The activity log still verifies in another time zone
    Given the installation's time zone is "Pacific/Auckland"
    When I check the activity log
    Then the log is intact

  # R7: the entries are in UTC: just before the day, its first and its last second, and just after it
  @US-247 @iso27001-A.8.15 @integration
  Scenario Outline: A period covers whole days in the installation's time zone
    Given the installation's time zone is "<zone>"
    And the activity log of "Acme Portal" has entries at "<before>, <first>, <last>, <after>"
    Then the activity of "Acme Portal" on "<day>" is the entries at "<first>, <last>"
    And the organisation's activity on "<day>" is the entries at "<first>, <last>"
    And the exported activity log for "<day>" has only the UTC times "<first>, <last>"
    When I create the audit package of "Acme Portal" from "<day>" to "<day>"
    Then the audit package's activity log for "<day>" has only the UTC times "<first>, <last>"

    Examples: a winter day, a summer day, the days with 23 and 25 hours, a zone behind UTC that skips midnight
      | zone              | day        | before               | first                | last                 | after                |
      | Europe/Copenhagen | 2026-12-02 | 2026-12-01T22:59:59Z | 2026-12-01T23:00:00Z | 2026-12-02T22:59:59Z | 2026-12-02T23:00:00Z |
      | Europe/Copenhagen | 2027-07-01 | 2027-06-30T21:59:59Z | 2027-06-30T22:00:00Z | 2027-07-01T21:59:59Z | 2027-07-01T22:00:00Z |
      | Europe/Copenhagen | 2027-03-28 | 2027-03-27T22:59:59Z | 2027-03-27T23:00:00Z | 2027-03-28T21:59:59Z | 2027-03-28T22:00:00Z |
      | Europe/Copenhagen | 2026-10-25 | 2026-10-24T21:59:59Z | 2026-10-24T22:00:00Z | 2026-10-25T22:59:59Z | 2026-10-25T23:00:00Z |
      | America/Santiago  | 2026-09-06 | 2026-09-06T03:59:59Z | 2026-09-06T04:00:00Z | 2026-09-07T02:59:59Z | 2026-09-07T03:00:00Z |

  # 00:30 Danish time: the change was made at 00:10 the same day, so a package up to today has it
  @US-247 @iso27001-A.8.15 @integration
  Scenario: An audit package without dates has what happened since midnight
    Given the time is "2026-11-12T23:30:00Z"
    And the activity log of "Acme Portal" has entries at "2026-11-12T23:10:00Z"
    When I create the audit package of "Acme Portal"
    Then the audit package's activity log has the UTC time "2026-11-12T23:10:00Z"

  @US-247 @iso27001-7.5.3 @integration
  Scenario: A locked report keeps its fingerprint in another time zone
    Given the time is "2026-12-30T09:05:00Z"
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"
    And I have locked the traceability report of "Acme Portal" for "team"
    And the installation's time zone is "Pacific/Auckland"
    When I check the downloaded file of that report
    Then the check says "Matches the report locked on 30-12-2026 22:05"
