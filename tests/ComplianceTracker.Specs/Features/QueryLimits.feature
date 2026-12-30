Feature: Each page has a limit on database queries

  # US-139: the important pages make a fixed number of database queries, whatever the amount of data, so a page that
  # would get slow as the data grows (N+1 queries) is caught here before it reaches a customer. A limit is only raised
  # in the same pull request as the change that needs it, with the reason (R4).

  Background:
    Given an empty database
    And "Anna" has created the organisation "Acme ApS"
    And I am signed in as "Anna"
    And the project "Acme Portal" exists
    And "CRA – Regulation (EU) 2024/2847" is switched on
    And "Acme Portal" uses "CRA – Regulation (EU) 2024/2847"

  @US-139 @iso27001-A.8.6 @integration
  Scenario: The pages do not make more queries with more data
    Given "Acme Portal" has 5 user stories, 3 risks and 3 pieces of evidence on its requirements
    And I count the queries of the important pages
    When "Acme Portal" gets 200 user stories, 60 risks and 100 pieces of evidence on its requirements
    And the organisation gets 15 more projects that use the same framework
    # The limits are just above what the pages made on 12-11-2026 (B96).
    # US-155: the traceability download reads the "needs action" marks too (one query): 50 -> 53.
    # US-159: the Risks tab reads the links behind each risk in five fixed queries: 13 -> 18.
    # US-194: the traceability download adds the lifecycle checklist and the phase changes (classification, risks, scans,
    # findings, SBOM, ticks, own items, log, per framework): fixed queries, 53 -> 63.
    # US-192: the Overview's checklist reads the organisation's own checklist items (one query): 52 -> 53.
    # #52: the phase card lists the project's evidence for "+ Evidence" on a checklist item (one query): 53 -> 54.
    # US-204: the compliance view reads the organisation's "documentation is enough" decisions (one query each time it is
    # built): Overview 54 -> 55, Evidence 35 -> 36, Work items 30 -> 31, Reports 30 -> 31, Traceability download 63 -> 65.
    # US-109: the Overview counts the finished work items that do not meet the Definition of Done (the project, the
    # Definition of Done and the ticks: three fixed queries, only when something is finished): Overview 55 -> 58.
    # US-040: the Reports tab reads the management report texts and whether the member may change them (fixed queries;
    # the figures only when there are texts): Reports 31 -> 33.
    # US-216: the ISMS start page reads each part of the ISMS once (the risks of all projects in one query): 17.
    # US-227: sign-in lands on Home instead of the projects. Home reads the tasks, the decisions, the ISMS week and the
    # approvals, each kind for all the projects at once (before, My tasks read them per project: 244 with 16 projects): 35.
    # US-220: the Link page reads the compliance view and the evidence overview, each once: 57.
    # US-232: the Compliance tab has its own loader and reads only what it shows (not the work items, the evidence or
    # the risks): 54 -> 30. A requirement's page reads the compliance view once, its evidence and its risks: 37.
    # US-231: the Link page reads the compliance view once (the evidence overview is built from it): 57 -> 35. One piece
    # of evidence on its own address reads the Evidence tab and who has seen the piece: 38.
    # US-234: the Reports tab has its own loader and reads the requirements once: 33 -> 31. The audit package's check
    # (?check=1) gets a limit of its own: 68.
    # US-230: the small tabs have their own loaders and read only what they show: Project activity 14 -> 11. The
    # Frameworks tab, Suggestions and Security events get limits of their own: 11, 34 and 13.
    # US-233: the Scans and Product requirements tabs have their own loaders (Work items stays within 31). The Scans tab
    # gets a limit of its own: 34.
    # US-238: the project's requirements are read once per request; the audit package's check read them in several of
    # its parts: Reports check 68 -> 48. The traceability download makes its file before it logs and saves, so the save no
    # longer makes it read the requirements a second time (measured 45): 65 -> 47. The technical documentation as PDF does
    # the same and gets a limit of its own (measured 53): 55.
    Then each page stays within its limit and does not grow with the data:
      | Page                  | Limit |
      | Home                  | 35    |
      | Projects              | 12    |
      | Overview              | 58    |
      | Compliance            | 30    |
      | Requirement page      | 37    |
      | Evidence              | 36    |
      | Evidence piece        | 38    |
      | Link                  | 35    |
      | Risks                 | 18    |
      | Work items            | 31    |
      | Scans                 | 34    |
      | Reports               | 31    |
      | Reports check         | 48    |
      | Project activity      | 11    |
      | Frameworks tab        | 11    |
      | Suggestions           | 34    |
      | Security events       | 13    |
      | Frameworks            | 5     |
      | Organisation activity | 8     |
      | Traceability download | 47    |
      | ISMS                  | 17    |
      | Technical documentation | 55    |
