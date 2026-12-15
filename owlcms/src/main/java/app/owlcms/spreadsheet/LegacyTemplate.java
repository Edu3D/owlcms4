package app.owlcms.spreadsheet;

import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Collections;
import java.util.regex.Pattern;

import org.apache.poi.ss.usermodel.Cell;
import org.apache.poi.ss.usermodel.CellType;
import org.apache.poi.ss.usermodel.Row;
import org.apache.poi.ss.usermodel.Sheet;
import org.apache.poi.ss.usermodel.Workbook;
import org.apache.poi.ss.util.CellReference;
import org.jxls.transform.poi.JxlsPoiTemplateFillerBuilder;

/** Convert bundled JXLS 1 command rows in memory before JXLS 3 reads the areas. */
public final class LegacyTemplate {
	private static final Pattern ATTRIBUTE = Pattern.compile("(\\w+)=([\"'])(.*?)\\2");

	private record Block(String tag, int first, int last) {
	}

	private LegacyTemplate() {
	}

	public static JxlsPoiTemplateFillerBuilder builder() {
		return JxlsPoiTemplateFillerBuilder.newInstance().withTemplatePreprocessor((template, streaming, logger) -> {
			for (Sheet sheet : (Workbook) template) {
				adapt(sheet);
			}
		});
	}

	private static void adapt(Sheet sheet) {
		var stack = new ArrayDeque<Block>();
		var blocks = new ArrayList<Block>();
		var remove = new ArrayList<Integer>();
		int width = 0;
		for (Row row : sheet) {
			width = Math.max(width, row.getLastCellNum());
			Cell first = row.getCell(0);
			if (first == null || first.getCellType() != CellType.STRING) {
				continue;
			}
			String tag = first.getStringCellValue().trim();
			int position = row.getRowNum() - remove.size();
			if (tag.startsWith("<jx:forEach ") || tag.startsWith("<jx:if ")) {
				stack.push(new Block(tag, position, -1));
			} else if (tag.equals("</jx:forEach>") || tag.equals("</jx:if>")) {
				if (stack.isEmpty() || !stack.peek().tag().startsWith("<" + tag.substring(2, tag.length() - 1) + " ")) {
					throw new IllegalArgumentException(sheet.getSheetName() + " " + first.getAddress());
				}
				Block start = stack.pop();
				blocks.add(new Block(start.tag(), start.first(), position - 1));
			} else {
				continue;
			}
			for (Cell cell : row) {
				if (cell != first && cell.getCellType() != CellType.BLANK && !cell.toString().isBlank()) {
					throw new IllegalArgumentException(sheet.getSheetName() + " " + cell.getAddress());
				}
			}
			remove.add(row.getRowNum());
		}
		if (!stack.isEmpty()) {
			throw new IllegalArgumentException(sheet.getSheetName());
		}
		if (remove.isEmpty()) {
			return;
		}
		Collections.reverse(remove);
		for (int index : remove) {
			sheet.removeRow(sheet.getRow(index));
			if (index < sheet.getLastRowNum()) {
				sheet.shiftRows(index + 1, sheet.getLastRowNum(), -1, true, false);
			}
		}
		String column = CellReference.convertNumToColString(width - 1);
		comment(sheet, 0, "jx:area(lastCell=\"" + column + (sheet.getLastRowNum() + 1) + "\")");
		Collections.reverse(blocks);
		for (Block block : blocks) {
			var attributes = ATTRIBUTE.matcher(block.tag());
			var command = new StringBuilder(block.tag().startsWith("<jx:if ") ? "jx:if(" : "jx:each(");
			while (attributes.find()) {
				String name = attributes.group(1);
				String value = attributes.group(3);
				if (value.startsWith("${") && value.endsWith("}")) {
					value = value.substring(2, value.length() - 1).trim();
				}
				if (name.equals("varStatus")) {
					name = "varIndex";
				} else if (name.equals("groupBy")) {
					command.append("var=\"group\" ");
					value = "group." + value;
				} else if (name.equals("test")) {
					name = "condition";
				}
				command.append(name).append("=\"").append(value.replace('"', '\'')
				        .replace("lStatus.index", "lStatus")).append("\" ");
			}
			command.append("lastCell=\"").append(column).append(block.last() + 1).append("\")");
			comment(sheet, block.first(), command.toString());
		}
	}

	private static void comment(Sheet sheet, int index, String command) {
		Row row = sheet.getRow(index);
		if (row == null) {
			row = sheet.createRow(index);
		}
		Cell cell = row.getCell(0, Row.MissingCellPolicy.CREATE_NULL_AS_BLANK);
		var helper = sheet.getWorkbook().getCreationHelper();
		var note = cell.getCellComment();
		if (note == null) {
			var anchor = helper.createClientAnchor();
			anchor.setRow1(index);
			anchor.setRow2(index + 2);
			anchor.setCol1(0);
			anchor.setCol2(3);
			note = sheet.createDrawingPatriarch().createCellComment(anchor);
			cell.setCellComment(note);
		} else {
			command = note.getString().getString() + "\n" + command;
		}
		note.setString(helper.createRichTextString(command));
	}
}
