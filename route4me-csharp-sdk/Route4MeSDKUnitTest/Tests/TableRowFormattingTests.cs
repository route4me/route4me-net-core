using System;
using System.Data;

using NUnit.Framework;

using Route4MeSDK.DataTypes;

namespace Route4MeSDKUnitTest.Tests
{
    [TestFixture]
    public class TableRowFormattingTests
    {
        [Test]
        public void ColumnsUseNamesRegardlessOfCellValues()
        {
            var table = new DataTable();
            table.Columns.Add("Name");
            table.Columns.Add("Count", typeof(int));
            var row = table.Rows.Add("First", 3);
            Assert.That(DatabaseHelper.RowToColumnString(row), Is.EqualTo("([Name], [Count])"));
        }

        [Test]
        public void ValuesUseTheCurrentRowAndKeepEmptyPositions()
        {
            var table = new DataTable();
            table.Columns.Add("Blank");
            table.Columns.Add("Name");
            table.Columns.Add("Count", typeof(int));
            var row = table.Rows.Add(DBNull.Value, "O'Brien", 3);
            Assert.That(DatabaseHelper.RowToValueString(row), Is.EqualTo("('', 'O`Brien', '3')"));
        }

        [Test]
        public void SingleEmptyCellIsStillAValue()
        {
            var table = new DataTable();
            table.Columns.Add("Name");
            var row = table.Rows.Add("");
            Assert.That(DatabaseHelper.RowToValueString(row), Is.EqualTo("('')"));
        }

        [Test]
        public void EmptySchemaHasNoColumnsOrValues()
        {
            var row = new DataTable().NewRow();
            Assert.That(DatabaseHelper.RowToColumnString(row), Is.Empty);
            Assert.That(DatabaseHelper.RowToValueString(row), Is.Empty);
        }
    }
}