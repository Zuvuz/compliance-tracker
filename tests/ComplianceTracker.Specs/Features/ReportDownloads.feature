Feature: A report download is logged when the file was made

  # US-238: the file is made before the download is logged and saved, so the activity log never says that someone got a
  # report they did not get, and the requirements are not read again after the save (QueryLimits.feature).

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"

  @US-238 @iso27001-A.8.15 @integration
  Scenario Outline: A download that fails is not logged
    When I download the "<report>" of "Acme Portal" as "<format>" and making the file fails
    Then the activity log has no "ReportDownloaded"
    When I download the "<report>" of "Acme Portal" as "<format>"
    Then the activity log has one "ReportDownloaded", saying "<logged>"

    Examples:
      | report                 | format | logged                                   |
      | Traceability           | xlsx   | Excel for                                |
      | Traceability           | pdf    | PDF for                                  |
      | TechnicalDocumentation | docx   | Word for Technical documentation (draft) |
      | TechnicalDocumentation | pdf    | PDF for Technical documentation (draft)  |
