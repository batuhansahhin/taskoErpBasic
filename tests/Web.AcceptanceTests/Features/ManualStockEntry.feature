@ManualStockEntry
Feature: Manual stock entry
    One shared list and form covers stock document pages

Scenario: User sees the manual stock entry list and form
    Given a signed-in user opens the manual stock entry page
    Then the shared document list and form are visible
