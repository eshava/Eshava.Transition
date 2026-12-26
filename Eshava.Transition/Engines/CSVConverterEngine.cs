using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Eshava.Core.Extensions;
using Eshava.Transition.Enums;
using Eshava.Transition.Extensions;
using Eshava.Transition.Interfaces;
using Eshava.Transition.Models;
using Eshava.Transition.Models.CSV;

namespace Eshava.Transition.Engines
{
	public class CSVConverterEngine : AbstractConverterEngine, IConverterEngine
	{
		public ContentFormat ContentFormat => ContentFormat.Csv;

		public IEnumerable<T> Convert<T>(DataProperty configuration, string data, bool removeDublicates = true) where T : class, IEmpty
		{
			if (data.IsNullOrEmpty())
			{
				return new List<T>();
			}

			data = data.Replace("\r", "");

			var dataRows = configuration.HasSurroundingQuotationMarksCSV
				? SplitQuotedDataRows(data, configuration.SeparatorCSVColumn, configuration.StartRowIndexCSV)
				: data.Split('\n');
			var dataRecords = new List<T>();
			var columnSettings = new CSVColumnSettings
			{
				DataRows = dataRows,
				HasColumnRow = configuration.HasColumnNamesCSV,
				HasSurroundingQuotationMarks = configuration.HasSurroundingQuotationMarksCSV,
				Separator = configuration.SeparatorCSVColumn,
				StartRowIndex = configuration.StartRowIndexCSV
			};

			var settings = new CSVSettings
			{
				ColumnNames = GetColumnNames(columnSettings),
				Properties = configuration.DataProperties,
				Separator = configuration.SeparatorCSVColumn,
				CultureInfo = configuration.CultureCode.GetCultureInfo(),
				HasSurroundingQuotationMarks = configuration.HasSurroundingQuotationMarksCSV
			};

			var startRowIndex = configuration.StartRowIndexCSV + (configuration.HasColumnNamesCSV ? 1 : 0);
			for (var rowIndex = startRowIndex; rowIndex < dataRows.Length; rowIndex++)
			{
				settings.DataRow = dataRows[rowIndex];
				var dataRecord = ProcessDataRow<T>(settings);

				if (!(dataRecord?.IsEmpty ?? false))
				{
					dataRecords.Add(dataRecord);
				}
			}

			return removeDublicates ? RemoveDoublets(configuration, dataRecords) : dataRecords;
		}

		private Dictionary<string, int> GetColumnNames(CSVColumnSettings columnSettings)
		{
			if (columnSettings.DataRows.Length == 0 || columnSettings.DataRows.Length <= columnSettings.StartRowIndex)
			{
				throw new ArgumentException($"{nameof(columnSettings.DataRows)} must no be empty");
			}

			string[] columns = null;
			var settings = new CSVSettings
			{
				Separator = columnSettings.Separator,
				HasSurroundingQuotationMarks = columnSettings.HasSurroundingQuotationMarks
			};

			if (columnSettings.HasColumnRow)
			{
				settings.DataRow = columnSettings.DataRows[columnSettings.StartRowIndex];
				columns = GetDataCells(settings);
			}
			else
			{
				foreach (var columnRow in columnSettings.DataRows.Skip(columnSettings.StartRowIndex))
				{
					settings.DataRow = columnRow;
					var dataCells = GetDataCells(settings);
					if (columns == null || columns.Length < dataCells.Length)
					{
						columns = dataCells;
					}
				}
			}

			var columnsDictionary = new Dictionary<string, int>();

			for (var i = 0; i < columns.Length; i++)
			{
				columnsDictionary.Add(columnSettings.HasColumnRow ? columns[i] : i.ToString(), i);
			}

			return columnsDictionary;
		}

		private string[] GetDataCells(CSVSettings settings)
		{
			var dataRow = TrimDataRow(settings.DataRow, settings.Separator);
			if (!settings.HasSurroundingQuotationMarks)
			{
				return dataRow.Split(settings.Separator);
			}

			var position = 0;

			return ReadQuotedDataRow(dataRow, settings.Separator, ref position);
		}

		/// <summary>
		/// Removes the white space around a row. A separator that is white space itself (tab) is kept, because it marks an empty cell
		/// </summary>
		private string TrimDataRow(string dataRow, char separator)
		{
			var start = 0;
			var end = dataRow.Length;

			while (start < end && Char.IsWhiteSpace(dataRow[start]) && dataRow[start] != separator)
			{
				start++;
			}

			while (end > start && Char.IsWhiteSpace(dataRow[end - 1]) && dataRow[end - 1] != separator)
			{
				end--;
			}

			return dataRow.Substring(start, end - start);
		}

		/// <summary>
		/// Splits the text into rows, a line break inside quotation marks belongs to the cell.
		/// The lines before the start row are not part of the table and are taken as they are. Empty rows are left out.
		/// </summary>
		private string[] SplitQuotedDataRows(string data, char separator, int startRowIndex)
		{
			var dataRows = new List<string>();
			var position = 0;

			while (dataRows.Count < startRowIndex && position < data.Length)
			{
				var lineEnd = data.IndexOf('\n', position);
				lineEnd = lineEnd < 0 ? data.Length : lineEnd;
				dataRows.Add(data.Substring(position, lineEnd - position));
				position = lineEnd + 1;
			}

			while (position < data.Length)
			{
				var start = position;
				ReadQuotedDataRow(data, separator, ref position);

				var dataRow = data.Substring(start, position - start);
				if (TrimDataRow(dataRow, separator).Length > 0)
				{
					dataRows.Add(dataRow);
				}
			}

			return dataRows.ToArray();
		}

		/// <summary>
		/// Reads the cells of one row according to RFC 4180, starting at the position and moving it behind the row.
		/// Quoted and unquoted cells can be mixed. A quotation mark inside an unquoted cell is an ordinary character.
		/// </summary>
		private string[] ReadQuotedDataRow(string data, char separator, ref int position)
		{
			var dataCells = new List<string>();
			var dataCell = new StringBuilder();
			var openingPosition = 0;
			var isQuotedCell = false;
			var isInsideQuotationMarks = false;

			while (position < data.Length)
			{
				var character = data[position];
				position++;

				if (isInsideQuotationMarks)
				{
					if (character != '\"')
					{
						dataCell.Append(character);
					}
					else if (position < data.Length && data[position] == '\"')
					{
						dataCell.Append(character);
						position++;
					}
					else
					{
						isInsideQuotationMarks = false;
					}
				}
				else if (character == '\n')
				{
					break;
				}
				else if (character == separator)
				{
					dataCells.Add(dataCell.ToString());
					dataCell.Clear();
					isQuotedCell = false;
				}
				else if (character == '\"' && !isQuotedCell && String.IsNullOrWhiteSpace(dataCell.ToString()))
				{
					dataCell.Clear();
					openingPosition = position - 1;
					isQuotedCell = true;
					isInsideQuotationMarks = true;
				}
				else if (!isQuotedCell || !Char.IsWhiteSpace(character))
				{
					dataCell.Append(character);
				}
			}

			if (isInsideQuotationMarks)
			{
				var lineNumber = data.Take(openingPosition).Count(character => character == '\n') + 1;

				throw new FormatException($"The quotation mark opened in line {lineNumber} is not closed");
			}

			dataCells.Add(dataCell.ToString());

			return dataCells.ToArray();
		}

		private T ProcessDataRow<T>(CSVSettings settings) where T : class
		{
			var dataCells = GetDataCells(settings);

			var dataRecordSettings = new CSVSettingsDataRecord
			{
				ColumnNames = settings.ColumnNames,
				Properties = settings.Properties,
				DataCells = dataCells,
				DataRecord = null,
				DataRecordType = typeof(T),
				CultureInfo = settings.CultureInfo
			};

			return ProcessDataRowForDataRecordType(dataRecordSettings) as T;
		}

		private object ProcessDataRowForDataRecordType(CSVSettingsDataRecord settings)
		{
			if (settings.DataRecord == null)
			{
				settings.DataRecord = Activator.CreateInstance(settings.DataRecordType);
			}

			var propertyInfos = settings.DataRecord.GetType().GetProperties();

			foreach (var propertyInfo in propertyInfos)
			{
				var propertyTargets = settings.Properties.Where(p => p.PropertyTarget.Equals(propertyInfo.Name));

				if (!propertyTargets.Any())
				{
					continue;
				}

				ProcessPropertyInfo(propertyTargets, propertyInfo, settings);
			}

			return settings.DataRecord;
		}

		private void ProcessPropertyInfo(IEnumerable<DataProperty> propertyTargets, PropertyInfo propertyInfo, CSVSettingsDataRecord settings)
		{
			foreach (var propertyTarget in propertyTargets)
			{
				if (propertyTarget.HasMapping)
				{
					SetPropertyValue(propertyInfo, settings.DataRecord, propertyTarget.MappedValue, settings.CultureInfo);
				}
				else
				{
					var columnIndex = settings.ColumnNames.ContainsKey(propertyTarget.PropertySource ?? "") ? settings.ColumnNames[propertyTarget.PropertySource] : -1;

					if (columnIndex >= settings.DataCells.Length)
					{
						continue;
					}

					if (columnIndex == -1)
					{
						CheckAndProcessDefaultColumnIndex(settings, propertyTarget, propertyInfo);

						continue;
					}

					var rawValue = settings.DataCells[columnIndex];
					if (propertyTarget.ValueMappings != null)
					{
						var mapping = propertyTarget.ValueMappings.FirstOrDefault(m =>
							(m.Source.IsNullOrEmpty() && rawValue.IsNullOrEmpty())
							|| (!m.Source.IsNullOrEmpty() && m.Source.Equals(rawValue, StringComparison.InvariantCultureIgnoreCase))
						);

						if (mapping != default && !mapping.Source.IsNullOrEmpty())
						{
							rawValue = mapping.Target;
						}
					}

					SetPropertyValue(propertyInfo, settings.DataRecord, rawValue, settings.CultureInfo);
				}
			}
		}

		private bool CheckAndProcessDefaultColumnIndex(CSVSettingsDataRecord settings, DataProperty propertyTarget, PropertyInfo propertyInfo)
		{
			if ((!(propertyTarget.DataProperties?.Any() ?? false) || !CheckIfClass(propertyInfo)) && !CheckIfIEnumerable(propertyInfo))
			{
				return false;
			}

			var dataRecordSettings = new CSVSettingsDataRecord
			{
				ColumnNames = settings.ColumnNames,
				Properties = propertyTarget.DataProperties,
				DataCells = settings.DataCells,
				CultureInfo = settings.CultureInfo
			};

			return CheckAndProcessEnumerables(dataRecordSettings, propertyInfo, settings.DataRecord) || CheckAndProcessDataClasses(dataRecordSettings, propertyInfo, settings.DataRecord);
		}

		private bool CheckAndProcessEnumerables(CSVSettingsDataRecord settings, PropertyInfo propertyInfo, object dataRecord)
		{
			if (CheckIfIEnumerable(propertyInfo))
			{
				var dataRecordEnumerable = propertyInfo.GetValue(dataRecord);

				if (dataRecordEnumerable == null)
				{
					dataRecordEnumerable = CreateIEnumerableInstance(propertyInfo.PropertyType);
					propertyInfo.SetValue(dataRecord, dataRecordEnumerable);
				}

				settings.DataRecord = null;
				settings.DataRecordType = propertyInfo.PropertyType.GetGenericArguments()[0];

				var childDataRecord = ProcessDataRowForDataRecordType(settings) as IEmpty;

				if (!(childDataRecord?.IsEmpty ?? false))
				{
					dataRecordEnumerable.GetType().GetMethod("Add").Invoke(dataRecordEnumerable, new[] { childDataRecord });
				}

				return true;
			}

			return false;
		}

		private bool CheckAndProcessDataClasses(CSVSettingsDataRecord settings, PropertyInfo propertyInfo, object dataRecord)
		{
			if (CheckIfClass(propertyInfo))
			{
				settings.DataRecord = propertyInfo.GetValue(dataRecord);
				settings.DataRecordType = propertyInfo.PropertyType;

				var childDataRecord = ProcessDataRowForDataRecordType(settings);

				if (childDataRecord != null)
				{
					propertyInfo.SetValue(dataRecord, childDataRecord);
				}

				return true;
			}

			return false;
		}


		public IEnumerable<string> Convert<T>(DataProperty configuration, IEnumerable<T> data) where T : class
		{
			var columnHeaderRow = GetColumnHeaderRow(configuration);
			var dataRows = new List<string[]>();
			var cultureInfo = configuration.CultureCode.GetCultureInfo();

			if (configuration.HasColumnNamesCSV)
			{
				dataRows.Add(columnHeaderRow);
			}

			if (data !=default && data.Any())
			{
				foreach (var dataItem in data)
				{
					dataRows.AddRange(ProcessDataRecord(dataItem, configuration, columnHeaderRow.Length, cultureInfo, configuration.HasSurroundingQuotationMarksCSV));
				}
			}

			return new[] { TransformDataRowArraysToDataRowString(dataRows, configuration.SeparatorCSVColumn) };
		}

		private IEnumerable<string[]> ProcessDataRecord<T>(T dataRecord, DataProperty dataProperty, int columnCount, CultureInfo cultureInfo, bool hasSurroundingQuotationMarks) where T : class
		{
			return ProcessDataRecord(dataRecord, dataProperty, new string[columnCount], cultureInfo, hasSurroundingQuotationMarks);
		}

		private IEnumerable<string[]> ProcessDataRecord(object dataRecord, DataProperty dataProperty, string[] dataRow, CultureInfo cultureInfo, bool hasSurroundingQuotationMarks)
		{
			var originDataRow = dataRow;
			var dataRows = new List<string[]>();
			var subDataRows = new List<string[]>();

			if (dataProperty.DataProperties?.Any() ?? false)
			{
				var propertyInfos = dataRecord.GetType().GetProperties();

				foreach (var childDataProperty in dataProperty.DataProperties)
				{
					var propertyInfo = propertyInfos.SingleOrDefault(p => p.Name.Equals(childDataProperty.PropertyTarget));

					if (propertyInfo != null)
					{
						var settings = new CSVExportSettings
						{
							DataRecord = dataRecord,
							DataRow = dataRow,
							DataProperty = childDataProperty,
							PropertyInfo = propertyInfo,
							CultureInfo = cultureInfo,
							HasSurroundingQuotationMarks = hasSurroundingQuotationMarks
						};

						if (CheckIfIEnumerable(propertyInfo))
						{
							dataRow = ProcessEnumerableDataProperty(settings, originDataRow, subDataRows);
						}
						else if (CheckIfClass(propertyInfo))
						{
							dataRow = ProcessClassDataProperty(settings);
						}
						else if (!childDataProperty.HasMapping)
						{
							settings.PropertyInfos = propertyInfos;
							ProcessPrimitiveDataProperty(settings);
						}
					}
				}

				dataRows.AddRange(CombineDataRows(dataRow, subDataRows));
			}

			return dataRows;
		}

		private IEnumerable<string[]> CombineDataRows(string[] dataRow, IEnumerable<string[]> subDataRows)
		{
			var dataRows = new List<string[]>();

			if (subDataRows.Any())
			{
				foreach (var subDataRow in subDataRows)
				{
					var dataRowClone = dataRow.ToArray();
					for (var i = 0; i < dataRowClone.Length; i++)
					{
						if (!subDataRow[i].IsNullOrEmpty())
						{
							dataRowClone[i] = subDataRow[i];
						}
					}
					dataRows.Add(dataRowClone);
				}
			}
			else
			{
				dataRows.Add(dataRow);
			}

			return dataRows;
		}

		private void ProcessPrimitiveDataProperty(CSVExportSettings settings)
		{
			if (!CheckConditionalDataProperty(settings.DataRecord, settings.DataProperty, settings.PropertyInfos))
			{
				return;
			}

			var rawValue = GetRawValue(settings.DataRecord, settings.PropertyInfo, settings.CultureInfo) ?? "";
			if (!rawValue.IsNullOrEmpty())
			{
				rawValue = CheckAndApplyMapping(rawValue, settings.DataProperty);
			}

			if (settings.HasSurroundingQuotationMarks)
			{
				rawValue = SurroundWithQuotationMarks(rawValue);
			}

			settings.DataRow[settings.DataProperty.PropertySourceIndexCSV] = rawValue;
		}

		private string[] ProcessClassDataProperty(CSVExportSettings settings)
		{
			var dataRecordClass = settings.PropertyInfo.GetValue(settings.DataRecord);
			if (dataRecordClass != null)
			{
				settings.DataRow = ProcessDataRecord(dataRecordClass, settings.DataProperty, settings.DataRow, settings.CultureInfo, settings.HasSurroundingQuotationMarks).First();
			}

			return settings.DataRow;
		}

		private string[] ProcessEnumerableDataProperty(CSVExportSettings settings, string[] originDataRow, List<string[]> subDataRows)
		{
			var dataRecordEnumerable = settings.PropertyInfo.GetValue(settings.DataRecord) as System.Collections.IEnumerable;

			if (dataRecordEnumerable != null)
			{
				foreach (var subItem in dataRecordEnumerable)
				{
					var currentDataRow = settings.DataProperty.IsSameDataRecord ? settings.DataRow : originDataRow.ToArray();
					var enumerableResult = ProcessDataRecord(subItem, settings.DataProperty, currentDataRow, settings.CultureInfo, settings.HasSurroundingQuotationMarks);

					if (settings.DataProperty.IsSameDataRecord)
					{
						settings.DataRow = enumerableResult.First();
					}
					else
					{
						subDataRows.AddRange(enumerableResult);
					}
				}
			}

			return settings.DataRow;
		}

		private string[] GetColumnHeaderRow(DataProperty configuration)
		{
			var columnIndices = new Dictionary<int, string>();
			GetColumnIndices(configuration, columnIndices);

			var columns = new string[columnIndices.Keys.Max() + 1];

			for (var index = 0; index < columns.Length; index++)
			{
				if (columnIndices.ContainsKey(index))
				{
					if (configuration.HasSurroundingQuotationMarksCSV)
					{
						columns[index] = SurroundWithQuotationMarks(columnIndices[index]);
					}
					else
					{
						columns[index] = columnIndices[index];
					}
				}
			}

			return columns;
		}

		private void GetColumnIndices(DataProperty dataProperty, Dictionary<int, string> columnIndices)
		{
			if (!dataProperty.PropertySource.IsNullOrEmpty() && dataProperty.PropertySourceIndexCSV >= 0 && !columnIndices.ContainsKey(dataProperty.PropertySourceIndexCSV))
			{
				columnIndices.Add(dataProperty.PropertySourceIndexCSV, dataProperty.PropertySource);
			}

			if (dataProperty.DataProperties?.Any() ?? false)
			{
				foreach (var childDataProperty in dataProperty.DataProperties)
				{
					GetColumnIndices(childDataProperty, columnIndices);
				}
			}
		}

		private string SurroundWithQuotationMarks(string value)
		{
			return $"\"{value.Replace("\"", "\"\"")}\"";
		}

		private string TransformDataRowArraysToDataRowString(List<string[]> dataRows, char separator)
		{
			var stringBuilder = new StringBuilder();
			dataRows.ForEach(row => stringBuilder.AppendLine(String.Join(separator.ToString(), row)));

			return stringBuilder.ToString().TrimEnd(Environment.NewLine.ToArray());
		}
	}
}