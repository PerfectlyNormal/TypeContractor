namespace TypeContractor;

public enum ZodEnumType
{
	/// <summary>
	/// Each enum member name as an array
	/// </summary>
	/// <example>
	/// <code>
	/// // C#
	/// public enum LineEndings { CrLf = 0, Lf = 1 }
	/// 
	/// // TS
	/// export enum LineEndings { CrLf = 0, Lf = 1 }
	/// export const LineEndingsEnum = z.enum(["CrLf", "Lf"]);
	/// </code>
	/// </example>
	StringArray = 0,

	/// <summary>
	/// Use the native enum TypeScript generates
	/// </summary>
	/// <example>
	/// <code>
	/// // C#
	/// public enum LineEndings { CrLf = 0, Lf = 1 }
	/// 
	/// // TS
	/// export enum LineEndings { CrLf = 0, Lf = 1 }
	/// export const LineEndingsEnum = z.enum(LineEndings);
	/// </code>
	/// </example>
	TypeScriptEnum = 1,
}
