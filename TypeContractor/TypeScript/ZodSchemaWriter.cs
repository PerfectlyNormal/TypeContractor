using System.Globalization;
using System.Text;
using TypeContractor.Helpers;
using TypeContractor.Output;

namespace TypeContractor.TypeScript
{
	public static class ZodSchemaWriter
	{
		public const string LibraryImport = "import { z } from 'zod';";

		public static void Write(OutputType type, IEnumerable<OutputType> allTypes, StringBuilder builder, ZodEnumType zodEnumType)
		{
			builder.AppendLine("");

			if (type.IsEnum)
			{
				string enumContents;

				switch (zodEnumType)
				{
					case ZodEnumType.StringArray:
						var members = (type.EnumMembers ?? Enumerable.Empty<OutputEnumMember>()).Select(x => $"\"{x.DestinationName}\"");
						enumContents = $"[{string.Join(", ", members)}]";
						break;

					case ZodEnumType.TypeScriptEnum:
						enumContents = type.Name;
						break;

					default:
						throw new ArgumentOutOfRangeException(nameof(zodEnumType), zodEnumType, "Unexpected value of ZodEnumType enumeration");
				}

				builder.AppendLine(CultureInfo.InvariantCulture, $"export const {type.Name}Enum = z.enum({enumContents});");
				builder.AppendLine(CultureInfo.InvariantCulture, $"export type {type.Name}EnumType = z.infer<typeof {type.Name}Enum>;");
			}
			else
			{
				builder.AppendLine(CultureInfo.InvariantCulture, $"export const {type.Name}Schema = z.object({{");
				foreach (var property in type.Properties ?? Enumerable.Empty<OutputProperty>())
				{
					var output = GetZodOutputType(property, allTypes) ?? "z.any()";

					builder.AppendLine(CultureInfo.InvariantCulture, $"  {property.DestinationName}: {output},");
				}

				builder.AppendLine(CultureInfo.InvariantCulture, $"}});");
			}
		}

		public static string? BuildImport(OutputProperty import)
		{
			var sourceType = import.InnerSourceType ?? import.SourceType;
			if (TypeChecks.IsNullable(sourceType))
				sourceType = TypeChecks.GetGenericType(sourceType);

			var suffix = sourceType.IsEnum ? "Enum" : "Schema";
			var name = GetImportType(import.InnerSourceType, sourceType);
			return $"{name}{suffix}";
		}

		public static string? BuildImport(DestinationType returnType)
		{
			if (returnType.IsBuiltin)
				return null;

			var sourceType = returnType.InnerType ?? returnType.SourceType;
			if (sourceType?.IsEnum == true)
				return $"{returnType.ImportType}Enum";

			return $"{returnType.ImportType}Schema";
		}

		private static string GetImportType(Type? innerSourceType, Type sourceType)
		{
			if (innerSourceType is not null && TypeChecks.ImplementsIEnumerable(innerSourceType))
				return GetImportType(TypeChecks.GetGenericType(innerSourceType), sourceType);

			var name = innerSourceType?.Name ?? sourceType.Name;
			name = name.Split('`').First();
			return name;
		}

		private static string? GetZodOutputType(OutputProperty property, IEnumerable<OutputType> allTypes)
		{
			if (!property.IsBuiltin && property.SourceType.IsEnum)
				return $"{property.SourceType.Name.Split('`').First()}Enum";
			else if (!property.IsBuiltin && property.IsNullable && property.SourceType.IsGenericType)
			{
				var sourceType = TypeChecks.GetGenericType(property.SourceType);
				return $"{sourceType.Name.Split('`').First()}{GetSuffix(sourceType)}.nullable()";
			}

			string? output;
			// FIXME: Handle dictionaries better
			if (TypeChecks.ImplementsIDictionary(property.SourceType))
			{
				var keyOutput = "z.string()";
				var valueOutput = property.InnerSourceType is not null ? GetZodOutputType(property.InnerSourceType, allTypes, augment: true) : "z.any()";
				output = $"z.record({keyOutput}, {valueOutput})";
			}
			else if (!property.IsBuiltin && !property.IsNullable)
			{
				var sourceType = property.InnerSourceType ?? property.SourceType;
				var name = sourceType.Name;
				name = name.Split('`').First();
				output = $"{name}{GetSuffix(sourceType)}";
			}
			else if (property.IsBuiltin)
			{
				output = GetZodOutputType(property.SourceType, allTypes);
			}
			else if (!property.IsBuiltin && property.IsArray && property.InnerSourceType is not null)
			{
				var sourceType = property.InnerSourceType;
				var name = sourceType.Name;
				name = name.Split('`').First();
				output = $"{name}{GetSuffix(sourceType)}";
			}
			else
			{
				output = $"{property.SourceType.Name.Split('`').First()}Schema";
			}

			if (property.IsArray)
				output = $"z.array({output})";

			if (property.IsNullable)
				output += ".nullable()";
			else if (property.IsReadonly)
				output += ".readonly()";

			return output;
		}

		private static string GetSuffix(Type sourceType)
			=> sourceType.IsEnum ? "Enum" : "Schema";

		private static string? GetZodOutputType(Type sourceType, IEnumerable<OutputType> allTypes, bool augment = false)
		{
			string? output;

			if (IsOfType(sourceType, typeof(string)))
				output = "z.string()";
			else if (IsOfType(sourceType, typeof(Guid)))
				output = "z.guid()";
			else if (IsOfType(sourceType, typeof(int), typeof(long), typeof(float), typeof(double), typeof(short), typeof(byte), typeof(decimal)))
				output = "z.number()";
			else if (IsOfType(sourceType, typeof(bool)))
				output = "z.boolean()";
			else if (IsOfType(sourceType, typeof(DateTime), typeof(DateTimeOffset)))
				output = "z.iso.datetime({ offset: true })";
			else if (IsOfType(sourceType, typeof(DateOnly)))
				output = "z.iso.date()";
			else if (IsOfType(sourceType, typeof(TimeOnly)))
				output = "z.iso.time()";
			else if (IsOfType(sourceType, typeof(TimeSpan)))
				output = "z.string()"; // FIXME: Can assume some formatting here
			else if (TypeChecks.ImplementsIEnumerable(sourceType))
				output = GetZodOutputType(TypeChecks.GetGenericType(sourceType), allTypes, augment);
			else if (allTypes.Any(x => IsOfType(sourceType, x.ContractedType.Type)))
			{
				var targetType = allTypes.First(x => IsOfType(sourceType, x.ContractedType.Type));
				var suffix = targetType.IsEnum ? "Enum" : "Schema";
				output = $"{targetType.Name}{suffix}";
			}
			else
				output = "z.any()";

			if (augment)
				if (TypeChecks.ImplementsIEnumerable(sourceType))
					output = $"z.array({output})";
				else if (TypeChecks.IsNullable(sourceType))
					output += ".nullable()";

			return string.IsNullOrWhiteSpace(output) ? null : output;
		}

		private static bool IsOfType(Type check, params Type[] against)
		{
			foreach (var checkAgainst in against)
				if (check.FullName == checkAgainst.FullName)
					return true;
				else
				{
					if (TypeChecks.ImplementsIEnumerable(check))
						return IsOfType(TypeChecks.GetGenericType(check, 0), against);

					var type = Nullable.GetUnderlyingType(checkAgainst) ?? checkAgainst;
					if (type.IsValueType && typeof(Nullable<>).MakeGenericType(type).FullName == check.FullName)
						return true;
					else if (!type.IsValueType && type.FullName == check.FullName)
						return true;
				}

			return false;
		}
	}
}
