[← Back to the README](../README.md)

# Printing from a list

Many labels are the same design with different contents: a price label for every product, a name badge for every
guest, an address for every parcel. Open a **list** (a CSV file from Excel, Google Sheets or any program, or an
Excel workbook), and its columns become variables: `{Product}`, `{Price}`, `{EAN}`. Each row prints its own
label.

## The demo list

The [product label](demo/README.md) prints from `products.csv`, eight jars of jam with a column for each detail:

```csv
Product;Size;BestBefore;Price;EAN;Copies
Wild Blueberry Jam;350 g;31.10.2027;59,90;2001234000017;6
Lingonberry Preserve;350 g;30.11.2027;54,90;2001234000024;4
…
```

![A product label filled in from row 1 of the list, with Row 1 of 8 below it to step through the rows](images/main-hero.png)

The label shows one row at a time: step through the rows with the arrows under the label to see each one as it
will print. The status bar says how many rows and labels the list gives.

## The list window

**Home › From list** opens the list in a window of its own, where you choose what to print:

![The list window: eight products, one of them unticked, 29 labels to print](images/demolist.png)

- **Tick the rows** to print; **All** and **None** tick or clear them all.
- **Copies** can come from a column: here each product prints as many labels as its *Copies* column says.
- **Edit values** in place, add and delete rows and columns, and move rows up and down. Changes can be saved
  back to the file, saved as a new file, or used for this print only.
- **Preview** shows every label the choice gives, and **Print** prints them.

## Before printing

The print preview shows each label exactly as it will print, in the printer's own dots, numbered with the row it
came from:

![The print preview: the first six labels are row 1, then row 2 begins](images/preview.png)

If a label uses a column the list does not have, the app says which one before anything prints.

## Lists from other programs

A list does not have to be opened by hand: put a CSV or Excel file in the [watched folder](automation.md), and
it prints with the template that folder is named after.
