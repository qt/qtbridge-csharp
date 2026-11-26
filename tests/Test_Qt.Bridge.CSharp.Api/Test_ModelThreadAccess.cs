// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qt.Bridge.Models;
using Qt.DotNet;

namespace Test_Qt.Bridge.CSharp.Api
{
    [TestClass]
    public class Test_ModelThreadAccess
    {
        public sealed class Row : TreeNode<Row>, IEditable
        {
            public string Name { get; set; } = "before";
            public bool IsEditable => true;
            public object EditValue { get => Name; set => Name = (string)value; }
        }

        private sealed class Rows : ListModel<Row>
        {
            public Row Value { get; } = new();
            protected override int ItemCount() => 1;
            protected override Row Data(int index) => Value;
            protected override bool ClearItemData(int index) { Value.Name = ""; return true; }
        }

        private sealed class Cells : TableModel<Row>
        {
            public Row Value { get; } = new();
            protected override int Rows => 1;
            protected override int Columns => 1;
            protected override Row this[int row, int column] { get => Value; set { } }
            protected override bool ClearItemData(int row, int column)
            { Value.Name = ""; return true; }
        }

        private sealed class Nodes : TreeModel<Row>
        {
            protected override bool ClearNodeData(Row node) { node.Name = ""; return true; }
        }

        [TestMethod]
        [DataRow("list", "property")]
        [DataRow("list", "edit")]
        [DataRow("list", "clear")]
        [DataRow("table", "property")]
        [DataRow("table", "edit")]
        [DataRow("table", "clear")]
        [DataRow("tree", "property")]
        [DataRow("tree", "edit")]
        [DataRow("tree", "clear")]
        public void WorkerEditIsRejectedBeforeMutation(string kind, string operation)
        {
            CheckEdit(kind, operation, subscribed: true);
        }

        [TestMethod]
        [DataRow("list")]
        [DataRow("table")]
        [DataRow("tree")]
        public void UnusedModelCanBeFilledOnWorker(string kind)
        {
            CheckEdit(kind, "property", subscribed: false);
        }

        private static void CheckEdit(string kind, string operation, bool subscribed)
        {
            var previous = Adapter.MainThread;
            Adapter.MainThread = Thread.CurrentThread;
            try {
                Model model;
                Row row;
                switch (kind) {
                case "list":
                    var list = new Rows(); model = list; row = list.Value;
                    break;
                case "table":
                    var table = new Cells(); model = table; row = table.Value;
                    break;
                default:
                    var tree = new Nodes(); row = new Row(); tree.AddRoot(row); model = tree;
                    break;
                }

                var index = kind == "tree"
                    ? model.Index(0, 0, ModelIndex.Empty)
                    : new ModelIndex(0, 0);
                var role = operation == "edit"
                    ? 2
                    : model.RoleNames().Single(pair => pair.Value == "name").Key;
                var notifications = 0;
                if (subscribed)
                    model.ModelChanged += (_, _) => ++notifications;
                var edit = () =>
                {
                    if (operation == "clear")
                        model.ClearItemData(index);
                    else
                        Assert.IsTrue(model.SetData(index, "after", role));
                };
                Task.Factory.StartNew(() =>
                {
                    if (subscribed)
                        Assert.ThrowsExactly<InvalidOperationException>(edit);
                    else
                        edit();
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)
                    .GetAwaiter().GetResult();
                Assert.AreEqual(subscribed ? "before" : "after", row.Name);
                Assert.AreEqual(0, notifications);
                if (!subscribed)
                    return;

                edit();
                Assert.AreEqual(operation == "clear" ? "" : "after", row.Name);
                if (operation != "property")
                    return;

                model.ModelChanged += (_, _) => throw new FormatException();
                Assert.ThrowsExactly<FormatException>(edit);
            } finally {
                Adapter.MainThread = previous;
            }
        }
    }
}
