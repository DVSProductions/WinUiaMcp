package uiafixture;

import java.awt.Dimension;
import java.awt.GridLayout;
import java.util.ArrayList;
import java.util.List;
import javax.swing.DefaultListModel;
import javax.swing.JFrame;
import javax.swing.JList;
import javax.swing.JPanel;
import javax.swing.JScrollPane;
import javax.swing.JTable;
import javax.swing.JTree;
import javax.swing.table.AbstractTableModel;
import javax.swing.tree.DefaultMutableTreeNode;
import javax.swing.tree.DefaultTreeModel;

/** The "huge" scenario: a long list, a long table, a deep tree and a panel of many buttons. */
final class HugeFrame extends JFrame {
    HugeFrame() {
        super("UIA Fixture: huge (" + Fixture.KEY + ")");
        Fixture.id(this, "hugeForm");
        Options o = Fixture.options;
        JPanel root = new JPanel(null);

        DefaultListModel<String> items = new DefaultListModel<>();
        List<String> all = new ArrayList<>(o.items);
        for (int i = 1; i <= o.items; i++) all.add(String.format("Item %05d", i));
        items.addAll(all);
        JList<String> list = Fixture.named(Fixture.id(new JList<>(items), "hugeList"), "Huge list");
        list.setPrototypeCellValue("Item 00000");
        JScrollPane listScroll = new JScrollPane(list);
        listScroll.setBounds(10, 10, 220, 300);

        int rows = o.items / 2;
        JTable view = Fixture.named(Fixture.id(new JTable(new AbstractTableModel() {
            private final String[] columns = {"Row", "Value", "State"};

            @Override public int getRowCount() { return rows; }
            @Override public int getColumnCount() { return 3; }
            @Override public String getColumnName(int c) { return columns[c]; }

            @Override
            public Object getValueAt(int r, int c) {
                int i = r + 1;
                return switch (c) {
                    case 0 -> String.format("Row %05d", i);
                    case 1 -> Integer.toString(i * 3);
                    default -> i % 2 == 0 ? "on" : "off";
                };
            }
        }), "hugeView"), "Huge view");
        JScrollPane viewScroll = new JScrollPane(view);
        viewScroll.setBounds(240, 10, 360, 300);

        DefaultMutableTreeNode top = new DefaultMutableTreeNode("Deep tree");
        DefaultMutableTreeNode node = new DefaultMutableTreeNode("Level 01");
        top.add(node);
        for (int d = 2; d <= 40; d++) {
            DefaultMutableTreeNode child = new DefaultMutableTreeNode(String.format("Level %02d", d));
            node.add(child);
            node = child;
        }
        for (int s = 1; s <= 200; s++) top.add(new DefaultMutableTreeNode(String.format("Sibling %03d", s)));
        JTree tree = Fixture.named(Fixture.id(new JTree(new DefaultTreeModel(top)), "deepTree"), "Deep tree");
        tree.setRootVisible(false);
        tree.setShowsRootHandles(true);
        for (int i = 0; i < tree.getRowCount(); i++) tree.expandRow(i);
        JScrollPane treeScroll = new JScrollPane(tree);
        treeScroll.setBounds(610, 10, 370, 300);

        JPanel panel = Fixture.named(Fixture.id(new JPanel(new GridLayout(0, 10, 4, 4)), "buttonPanel"), "Button panel");
        for (int b = 1; b <= 1500; b++) {
            FixtureButton button = Fixture.id(new FixtureButton(String.format("Button %04d", b)), String.format("button%04d", b));
            button.setMargin(new java.awt.Insets(1, 1, 1, 1));
            button.setPreferredSize(new Dimension(90, 24));
            panel.add(button);
        }
        FixtureButton last = Fixture.id(new FixtureButton("Last button"), "lastButton");
        last.setMargin(new java.awt.Insets(1, 1, 1, 1));
        last.addActionListener(e -> Fixture.log("last-button"));
        panel.add(last);
        JScrollPane panelScroll = new JScrollPane(panel);
        panelScroll.setBounds(10, 320, 970, 330);
        panelScroll.getVerticalScrollBar().setUnitIncrement(28);

        root.add(listScroll);
        root.add(viewScroll);
        root.add(treeScroll);
        root.add(panelScroll);
        Faults.addControls(root, 660);
        root.setPreferredSize(new Dimension(1000, 700));
        setContentPane(root);
        pack();
        setLocation(60, 60);
    }
}
