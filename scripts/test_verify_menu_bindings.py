"""Regression tests for the CI menu-binding verifier."""

from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest


class VerifyMenuBindingsTests(unittest.TestCase):
	def verify(self, items, constants="", dispatcher="", window=""):
		with tempfile.TemporaryDirectory() as directory:
			root = Path(directory)
			scripts = root / "scripts"
			scripts.mkdir()
			shutil.copyfile(
				Path(__file__).with_name("verify_menu_bindings.py"),
				scripts / "verify_menu_bindings.py",
			)
			views = root / "src" / "RikerCommander" / "Views"
			(views / "Main").mkdir(parents=True)
			(views / "Main" / "MenuView.xaml").write_text(
				'<Menu xmlns="https://github.com/avaloniaui">' + items + "</Menu>",
				encoding="utf-8",
			)
			(views / "MainWindow.xaml").write_text(window, encoding="utf-8")
			menu = root / "src" / "RikerCommander.ViewModels" / "Implementations" / "Menu"
			menu.mkdir(parents=True)
			(menu / "MenuCommandIds.cs").write_text(constants, encoding="utf-8")
			(menu / "MenuViewModel.cs").write_text(dispatcher, encoding="utf-8")
			return subprocess.run(
				[sys.executable, str(scripts / "verify_menu_bindings.py")],
				capture_output=True,
				text=True,
				check=False,
			)

	def test_explicit_two_way_toggle_bindings_are_accepted(self):
		for toggle_type in ("CheckBox", "Radio"):
			with self.subTest(toggle_type=toggle_type):
				result = self.verify(
					f'<MenuItem Header="Toolbar" ToggleType="{toggle_type}" '
					'IsChecked="{Binding IsToolbarVisible, Mode=TwoWay}" />'
				)
				self.assertEqual(0, result.returncode, result.stdout + result.stderr)
				self.assertIn("toggle-bound: 1", result.stdout)
				self.assertIn("command-bound: 0", result.stdout)

	def test_invalid_or_non_writable_toggle_bindings_are_rejected(self):
		for attributes in (
			'ToggleType="CheckBox"',
			'ToggleType="CheckBox" IsChecked="True"',
			'ToggleType="CheckBox" IsChecked="{Binding IsToolbarVisible}"',
			'ToggleType="CheckBox" IsChecked="{Binding IsToolbarVisible, Mode=OneWay}"',
			'ToggleType="CheckBox" IsChecked="{Binding , Mode=TwoWay}"',
			'ToggleType="None" IsChecked="{Binding IsToolbarVisible, Mode=TwoWay}"',
			'IsChecked="{Binding IsToolbarVisible, Mode=TwoWay}"',
		):
			with self.subTest(attributes=attributes):
				result = self.verify(f'<MenuItem Header="Broken" {attributes} />')
				self.assertEqual(1, result.returncode, result.stdout + result.stderr)
				self.assertIn("  - Broken", result.stdout)

	def test_unbound_enabled_leaf_is_rejected(self):
		result = self.verify('<MenuItem Header="Broken" />')
		self.assertEqual(1, result.returncode, result.stdout + result.stderr)
		self.assertIn("Enabled leaves without a command or two-way toggle binding:", result.stdout)

	def test_disabled_leaf_is_accepted(self):
		result = self.verify('<MenuItem Header="Disabled" IsEnabled="False" />')
		self.assertEqual(0, result.returncode, result.stdout + result.stderr)
		self.assertIn("explicitly disabled: 1", result.stdout)

	def test_submenu_parent_does_not_need_a_command(self):
		result = self.verify(
			'<MenuItem Header="Parent"><MenuItem Header="Child" Command="{Binding Action}" /></MenuItem>'
		)
		self.assertEqual(0, result.returncode, result.stdout + result.stderr)
		self.assertIn("Menu leaves: 1; command-bound: 1; toggle-bound: 0", result.stdout)

	def test_defined_dispatched_command_is_accepted(self):
		result = self.verify(
			'<MenuItem Header="Action" Command="MenuCommandIds.Action" />',
			'public const string Action = "Action";',
			"case MenuCommandIds.Action:",
		)
		self.assertEqual(0, result.returncode, result.stdout + result.stderr)

	def test_undefined_command_is_rejected(self):
		result = self.verify('<MenuItem Header="Action" Command="MenuCommandIds.Missing" />')
		self.assertEqual(1, result.returncode, result.stdout + result.stderr)
		self.assertIn("Undefined command ids:\n  - Missing", result.stdout)

	def test_undispatched_window_command_is_rejected(self):
		result = self.verify(
			'<MenuItem Header="Action" Command="{Binding Action}" />',
			'public const string Missing = "Missing";',
			window="MenuCommandIds.Missing",
		)
		self.assertEqual(1, result.returncode, result.stdout + result.stderr)
		self.assertIn("Unhandled command ids:\n  - Missing", result.stdout)

	def test_toggle_binding_does_not_hide_unhandled_command(self):
		result = self.verify(
			'<MenuItem Header="Action" ToggleType="CheckBox" '
			'IsChecked="{Binding IsVisible, Mode=TwoWay}" Command="MenuCommandIds.Missing" />',
			'public const string Missing = "Missing";',
		)
		self.assertEqual(1, result.returncode, result.stdout + result.stderr)
		self.assertIn("Unhandled command ids:\n  - Missing", result.stdout)


if __name__ == "__main__":
	unittest.main()
