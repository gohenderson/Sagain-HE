// Ported from net/sf/saxon/om/StandardNames.java (Saxon-HE 13.1).
// Copyright (c) 2018-2026 Saxonica Limited; C# port copyright the Sagain-HE contributors.
// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0. If a copy
// of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// This Source Code Form is "Incompatible With Secondary Licenses", as defined by the MPL, v. 2.0.

using Sagain.Lib;

namespace Sagain.Om;

/// <summary>
/// Well-known names (XSLT elements and attributes, XML Schema types and elements, xml: and
/// xsi: attributes) and their fixed fingerprints: small integers, 128 to a namespace.
/// </summary>
internal static class StandardNames
{
    private const int DfltNs = 0;
    private const int XslNs = 1;
    private const int SaxonNs = 2;
    private const int XmlNs = 3;
    private const int XsNs = 4;
    private const int XsiNs = 5;

    private const int Dflt = 0;
    private const int Xsl = 128;
    private const int Saxon = 128 * 2;
    private const int Xml = 128 * 3;
    private const int Xs = 128 * 4;
    private const int Xsi = 128 * 5;

    private static readonly string?[] LocalNames = new string?[1023];
    private static readonly Dictionary<string, int> Lookup = new(1023);

    /// <summary>The fingerprint of <c>xsl:accept</c>.</summary>
    public const int XslAccept = Xsl;

    /// <summary>The fingerprint of <c>xsl:accumulator</c>.</summary>
    public const int XslAccumulator = Xsl + 1;

    /// <summary>The fingerprint of <c>xsl:accumulator-rule</c>.</summary>
    public const int XslAccumulatorRule = Xsl + 2;

    /// <summary>The fingerprint of <c>xsl:analyze-string</c>.</summary>
    public const int XslAnalyzeString = Xsl + 3;

    /// <summary>The fingerprint of <c>xsl:apply-imports</c>.</summary>
    public const int XslApplyImports = Xsl + 4;

    /// <summary>The fingerprint of <c>xsl:apply-templates</c>.</summary>
    public const int XslApplyTemplates = Xsl + 5;

    /// <summary>The fingerprint of <c>xsl:array</c>.</summary>
    public const int XslArray = Xsl + 6;

    /// <summary>The fingerprint of <c>xsl:array-member</c>.</summary>
    public const int XslArrayMember = Xsl + 7;

    /// <summary>The fingerprint of <c>xsl:assert</c>.</summary>
    public const int XslAssert = Xsl + 8;

    /// <summary>The fingerprint of <c>xsl:attribute</c>.</summary>
    public const int XslAttribute = Xsl + 9;

    /// <summary>The fingerprint of <c>xsl:attribute-set</c>.</summary>
    public const int XslAttributeSet = Xsl + 10;

    /// <summary>The fingerprint of <c>xsl:break</c>.</summary>
    public const int XslBreak = Xsl + 11;

    /// <summary>The fingerprint of <c>xsl:call-template</c>.</summary>
    public const int XslCallTemplate = Xsl + 12;

    /// <summary>The fingerprint of <c>xsl:catch</c>.</summary>
    public const int XslCatch = Xsl + 13;

    /// <summary>The fingerprint of <c>xsl:character-map</c>.</summary>
    public const int XslCharacterMap = Xsl + 14;

    /// <summary>The fingerprint of <c>xsl:choose</c>.</summary>
    public const int XslChoose = Xsl + 15;

    /// <summary>The fingerprint of <c>xsl:comment</c>.</summary>
    public const int XslComment = Xsl + 16;

    /// <summary>The fingerprint of <c>xsl:context-item</c>.</summary>
    public const int XslContextItem = Xsl + 17;

    /// <summary>The fingerprint of <c>xsl:copy</c>.</summary>
    public const int XslCopy = Xsl + 18;

    /// <summary>The fingerprint of <c>xsl:copy-of</c>.</summary>
    public const int XslCopyOf = Xsl + 19;

    /// <summary>The fingerprint of <c>xsl:decimal-format</c>.</summary>
    public const int XslDecimalFormat = Xsl + 20;

    /// <summary>The fingerprint of <c>xsl:document</c>.</summary>
    public const int XslDocument = Xsl + 22;

    /// <summary>The fingerprint of <c>xsl:element</c>.</summary>
    public const int XslElement = Xsl + 23;

    /// <summary>The fingerprint of <c>xsl:expose</c>.</summary>
    public const int XslExpose = Xsl + 24;

    /// <summary>The fingerprint of <c>xsl:evaluate</c>.</summary>
    public const int XslEvaluate = Xsl + 25;

    /// <summary>The fingerprint of <c>xsl:fallback</c>.</summary>
    public const int XslFallback = Xsl + 26;

    /// <summary>The fingerprint of <c>xsl:for-each</c>.</summary>
    public const int XslForEach = Xsl + 27;

    /// <summary>The fingerprint of <c>xsl:for-each-group</c>.</summary>
    public const int XslForEachGroup = Xsl + 28;

    /// <summary>The fingerprint of <c>xsl:fork</c>.</summary>
    public const int XslFork = Xsl + 31;

    /// <summary>The fingerprint of <c>xsl:function</c>.</summary>
    public const int XslFunction = Xsl + 32;

    /// <summary>The fingerprint of <c>xsl:global-context-item</c>.</summary>
    public const int XslGlobalContextItem = Xsl + 33;

    /// <summary>The fingerprint of <c>xsl:if</c>.</summary>
    public const int XslIf = Xsl + 34;

    /// <summary>The fingerprint of <c>xsl:import</c>.</summary>
    public const int XslImport = Xsl + 35;

    /// <summary>The fingerprint of <c>xsl:import-schema</c>.</summary>
    public const int XslImportSchema = Xsl + 36;

    /// <summary>The fingerprint of <c>xsl:include</c>.</summary>
    public const int XslInclude = Xsl + 37;

    /// <summary>The fingerprint of <c>xsl:item-type</c>.</summary>
    public const int XslItemType = Xsl + 38;

    /// <summary>The fingerprint of <c>xsl:iterate</c>.</summary>
    public const int XslIterate = Xsl + 40;

    /// <summary>The fingerprint of <c>xsl:key</c>.</summary>
    public const int XslKey = Xsl + 41;

    /// <summary>The fingerprint of <c>xsl:map</c>.</summary>
    public const int XslMap = Xsl + 42;

    /// <summary>The fingerprint of <c>xsl:map-entry</c>.</summary>
    public const int XslMapEntry = Xsl + 43;

    /// <summary>The fingerprint of <c>xsl:matching-substring</c>.</summary>
    public const int XslMatchingSubstring = Xsl + 44;

    /// <summary>The fingerprint of <c>xsl:merge</c>.</summary>
    public const int XslMerge = Xsl + 45;

    /// <summary>The fingerprint of <c>xsl:merge-action</c>.</summary>
    public const int XslMergeAction = Xsl + 46;

    /// <summary>The fingerprint of <c>xsl:merge-key</c>.</summary>
    public const int XslMergeKey = Xsl + 47;

    /// <summary>The fingerprint of <c>xsl:merge-source</c>.</summary>
    public const int XslMergeSource = Xsl + 48;

    /// <summary>The fingerprint of <c>xsl:message</c>.</summary>
    public const int XslMessage = Xsl + 50;

    /// <summary>The fingerprint of <c>xsl:mode</c>.</summary>
    public const int XslMode = Xsl + 51;

    /// <summary>The fingerprint of <c>xsl:namespace</c>.</summary>
    public const int XslNamespace = Xsl + 52;

    /// <summary>The fingerprint of <c>xsl:namespace-alias</c>.</summary>
    public const int XslNamespaceAlias = Xsl + 53;

    /// <summary>The fingerprint of <c>xsl:next-iteration</c>.</summary>
    public const int XslNextIteration = Xsl + 54;

    /// <summary>The fingerprint of <c>xsl:next-match</c>.</summary>
    public const int XslNextMatch = Xsl + 55;

    /// <summary>The fingerprint of <c>xsl:non-matching-substring</c>.</summary>
    public const int XslNonMatchingSubstring = Xsl + 56;

    /// <summary>The fingerprint of <c>xsl:note</c>.</summary>
    public const int XslNote = Xsl + 57;

    /// <summary>The fingerprint of <c>xsl:number</c>.</summary>
    public const int XslNumber = Xsl + 58;

    /// <summary>The fingerprint of <c>xsl:otherwise</c>.</summary>
    public const int XslOtherwise = Xsl + 59;

    /// <summary>The fingerprint of <c>xsl:on-completion</c>.</summary>
    public const int XslOnCompletion = Xsl + 60;

    /// <summary>The fingerprint of <c>xsl:on-empty</c>.</summary>
    public const int XslOnEmpty = Xsl + 61;

    /// <summary>The fingerprint of <c>xsl:on-non-empty</c>.</summary>
    public const int XslOnNonEmpty = Xsl + 62;

    /// <summary>The fingerprint of <c>xsl:output</c>.</summary>
    public const int XslOutput = Xsl + 63;

    /// <summary>The fingerprint of <c>xsl:override</c>.</summary>
    public const int XslOverride = Xsl + 64;

    /// <summary>The fingerprint of <c>xsl:output-character</c>.</summary>
    public const int XslOutputCharacter = Xsl + 65;

    /// <summary>The fingerprint of <c>xsl:package</c>.</summary>
    public const int XslPackage = Xsl + 66;

    /// <summary>The fingerprint of <c>xsl:param</c>.</summary>
    public const int XslParam = Xsl + 67;

    /// <summary>The fingerprint of <c>xsl:perform-sort</c>.</summary>
    public const int XslPerformSort = Xsl + 68;

    /// <summary>The fingerprint of <c>xsl:preserve-space</c>.</summary>
    public const int XslPreserveSpace = Xsl + 70;

    /// <summary>The fingerprint of <c>xsl:processing-instruction</c>.</summary>
    public const int XslProcessingInstruction = Xsl + 71;

    /// <summary>The fingerprint of <c>xsl:record</c>.</summary>
    public const int XslRecord = Xsl + 72;

    /// <summary>The fingerprint of <c>xsl:result-document</c>.</summary>
    public const int XslResultDocument = Xsl + 73;

    /// <summary>The fingerprint of <c>xsl:select</c>.</summary>
    public const int XslSelect = Xsl + 74;

    /// <summary>The fingerprint of <c>xsl:sequence</c>.</summary>
    public const int XslSequence = Xsl + 75;

    /// <summary>The fingerprint of <c>xsl:sort</c>.</summary>
    public const int XslSort = Xsl + 76;

    /// <summary>The fingerprint of <c>xsl:source-document</c>.</summary>
    public const int XslSourceDocument = Xsl + 77;

    /// <summary>The fingerprint of <c>xsl:strip-space</c>.</summary>
    public const int XslStripSpace = Xsl + 78;

    /// <summary>The fingerprint of <c>xsl:stylesheet</c>.</summary>
    public const int XslStylesheet = Xsl + 80;

    /// <summary>The fingerprint of <c>xsl:switch</c>.</summary>
    public const int XslSwitch = Xsl + 81;

    /// <summary>The fingerprint of <c>xsl:template</c>.</summary>
    public const int XslTemplate = Xsl + 82;

    /// <summary>The fingerprint of <c>xsl:text</c>.</summary>
    public const int XslText = Xsl + 83;

    /// <summary>The fingerprint of <c>xsl:transform</c>.</summary>
    public const int XslTransform = Xsl + 84;

    /// <summary>The fingerprint of <c>xsl:try</c>.</summary>
    public const int XslTry = Xsl + 85;

    /// <summary>The fingerprint of <c>xsl:use-package</c>.</summary>
    public const int XslUsePackage = Xsl + 86;

    /// <summary>The fingerprint of <c>xsl:value-of</c>.</summary>
    public const int XslValueOf = Xsl + 87;

    /// <summary>The fingerprint of <c>xsl:variable</c>.</summary>
    public const int XslVariable = Xsl + 90;

    /// <summary>The fingerprint of <c>xsl:when</c>.</summary>
    public const int XslWhen = Xsl + 91;

    /// <summary>The fingerprint of <c>xsl:where-populated</c>.</summary>
    public const int XslWherePopulated = Xsl + 92;

    /// <summary>The fingerprint of <c>xsl:with-param</c>.</summary>
    public const int XslWithParam = Xsl + 93;

    /// <summary>The fingerprint of <c>xsl:default-collation</c>.</summary>
    public const int XslDefaultCollation = Xsl + 100;

    /// <summary>The fingerprint of <c>xsl:default-mode</c>.</summary>
    public const int XslDefaultMode = Xsl + 101;

    /// <summary>The fingerprint of <c>xsl:default-validation</c>.</summary>
    public const int XslDefaultValidation = Xsl + 102;

    /// <summary>The fingerprint of <c>xsl:exclude-result-prefixes</c>.</summary>
    public const int XslExcludeResultPrefixes = Xsl + 103;

    /// <summary>The fingerprint of <c>xsl:expand-text</c>.</summary>
    public const int XslExpandText = Xsl + 104;

    /// <summary>The fingerprint of <c>xsl:extension-element-prefixes</c>.</summary>
    public const int XslExtensionElementPrefixes = Xsl + 105;

    /// <summary>The fingerprint of <c>xsl:inherit-namespaces</c>.</summary>
    public const int XslInheritNamespaces = Xsl + 106;

    /// <summary>The fingerprint of <c>xsl:schema-role</c>.</summary>
    public const int XslSchemaRole = Xsl + 107;

    /// <summary>The fingerprint of <c>xsl:type</c>.</summary>
    public const int XslType = Xsl + 108;

    /// <summary>The fingerprint of <c>xsl:use-attribute-sets</c>.</summary>
    public const int XslUseAttributeSets = Xsl + 109;

    /// <summary>The fingerprint of <c>xsl:use-when</c>.</summary>
    public const int XslUseWhen = Xsl + 110;

    /// <summary>The fingerprint of <c>xsl:validation</c>.</summary>
    public const int XslValidation = Xsl + 111;

    /// <summary>The fingerprint of <c>xsl:version</c>.</summary>
    public const int XslVersion = Xsl + 112;

    /// <summary>The fingerprint of <c>xsl:xpath-default-namespace</c>.</summary>
    public const int XslXpathDefaultNamespace = Xsl + 113;

    /// <summary>The fingerprint of <c>saxon:assign</c>.</summary>
    public const int SaxonAssign = Saxon + 1;

    /// <summary>The fingerprint of <c>saxon:deep-update</c>.</summary>
    public const int SaxonDeepUpdate = Saxon + 3;

    /// <summary>The fingerprint of <c>saxon:do</c>.</summary>
    public const int SaxonDo = Saxon + 6;

    /// <summary>The fingerprint of <c>saxon:doctype</c>.</summary>
    public const int SaxonDoctype = Saxon + 7;

    /// <summary>The fingerprint of <c>saxon:entity-ref</c>.</summary>
    public const int SaxonEntityRef = Saxon + 8;

    /// <summary>Java <c>SAXON_TABULATE_MAPS</c>.</summary>
    public const int SaxonTabulateMaps = Saxon + 9;

    /// <summary>The fingerprint of <c>saxon:while</c>.</summary>
    public const int SaxonWhile = Saxon + 15;

    /// <summary>The fingerprint of <c>saxon:param</c>.</summary>
    public const int SaxonParam = Saxon + 20;

    /// <summary>The fingerprint of <c>saxon:preprocess</c>.</summary>
    public const int SaxonPreprocess = Saxon + 21;

    /// <summary>The fingerprint of <c>saxon:distinct</c>.</summary>
    public const int SaxonDistinct = Saxon + 22;

    /// <summary>The fingerprint of <c>saxon:order</c>.</summary>
    public const int SaxonOrder = Saxon + 23;

    /// <summary>The fingerprint of <c>xml:base</c>.</summary>
    public const int XmlBase = Xml + 1;

    /// <summary>The fingerprint of <c>xml:space</c>.</summary>
    public const int XmlSpace = Xml + 2;

    /// <summary>The fingerprint of <c>xml:lang</c>.</summary>
    public const int XmlLang = Xml + 3;

    /// <summary>The fingerprint of <c>xml:id</c>.</summary>
    public const int XmlId = Xml + 4;

    /// <summary>The fingerprint of <c>xml:_langType</c>.</summary>
    public const int XmlLangType = Xml + 5;

    /// <summary>The fingerprint of <c>xml:_spaceType</c>.</summary>
    public const int XmlSpaceType = Xml + 6;

    /// <summary>The fingerprint of <c>xml:_zeroLengthStringType</c>.</summary>
    public const int XmlZeroLengthStringType = Xml + 7;

    /// <summary>The fingerprint of <c>xs:string</c>.</summary>
    public const int XsString = Xs + 1;

    /// <summary>The fingerprint of <c>xs:boolean</c>.</summary>
    public const int XsBoolean = Xs + 2;

    /// <summary>The fingerprint of <c>xs:decimal</c>.</summary>
    public const int XsDecimal = Xs + 3;

    /// <summary>The fingerprint of <c>xs:float</c>.</summary>
    public const int XsFloat = Xs + 4;

    /// <summary>The fingerprint of <c>xs:double</c>.</summary>
    public const int XsDouble = Xs + 5;

    /// <summary>The fingerprint of <c>xs:duration</c>.</summary>
    public const int XsDuration = Xs + 6;

    /// <summary>The fingerprint of <c>xs:dateTime</c>.</summary>
    public const int XsDateTime = Xs + 7;

    /// <summary>The fingerprint of <c>xs:time</c>.</summary>
    public const int XsTime = Xs + 8;

    /// <summary>The fingerprint of <c>xs:date</c>.</summary>
    public const int XsDate = Xs + 9;

    /// <summary>The fingerprint of <c>xs:gYearMonth</c>.</summary>
    public const int XsGYearMonth = Xs + 10;

    /// <summary>The fingerprint of <c>xs:gYear</c>.</summary>
    public const int XsGYear = Xs + 11;

    /// <summary>The fingerprint of <c>xs:gMonthDay</c>.</summary>
    public const int XsGMonthDay = Xs + 12;

    /// <summary>The fingerprint of <c>xs:gDay</c>.</summary>
    public const int XsGDay = Xs + 13;

    /// <summary>The fingerprint of <c>xs:gMonth</c>.</summary>
    public const int XsGMonth = Xs + 14;

    /// <summary>The fingerprint of <c>xs:hexBinary</c>.</summary>
    public const int XsHexBinary = Xs + 15;

    /// <summary>The fingerprint of <c>xs:base64Binary</c>.</summary>
    public const int XsBase64Binary = Xs + 16;

    /// <summary>The fingerprint of <c>xs:anyURI</c>.</summary>
    public const int XsAnyUri = Xs + 17;

    /// <summary>The fingerprint of <c>xs:QName</c>.</summary>
    public const int XsQName = Xs + 18;

    /// <summary>The fingerprint of <c>xs:NOTATION</c>.</summary>
    public const int XsNotation = Xs + 19;

    /// <summary>The fingerprint of <c>xs:integer</c>.</summary>
    public const int XsInteger = Xs + 21;

    /// <summary>The fingerprint of <c>xs:nonPositiveInteger</c>.</summary>
    public const int XsNonPositiveInteger = Xs + 22;

    /// <summary>The fingerprint of <c>xs:negativeInteger</c>.</summary>
    public const int XsNegativeInteger = Xs + 23;

    /// <summary>The fingerprint of <c>xs:long</c>.</summary>
    public const int XsLong = Xs + 24;

    /// <summary>The fingerprint of <c>xs:int</c>.</summary>
    public const int XsInt = Xs + 25;

    /// <summary>The fingerprint of <c>xs:short</c>.</summary>
    public const int XsShort = Xs + 26;

    /// <summary>The fingerprint of <c>xs:byte</c>.</summary>
    public const int XsByte = Xs + 27;

    /// <summary>The fingerprint of <c>xs:nonNegativeInteger</c>.</summary>
    public const int XsNonNegativeInteger = Xs + 28;

    /// <summary>The fingerprint of <c>xs:positiveInteger</c>.</summary>
    public const int XsPositiveInteger = Xs + 29;

    /// <summary>The fingerprint of <c>xs:unsignedLong</c>.</summary>
    public const int XsUnsignedLong = Xs + 30;

    /// <summary>The fingerprint of <c>xs:unsignedInt</c>.</summary>
    public const int XsUnsignedInt = Xs + 31;

    /// <summary>The fingerprint of <c>xs:unsignedShort</c>.</summary>
    public const int XsUnsignedShort = Xs + 32;

    /// <summary>The fingerprint of <c>xs:unsignedByte</c>.</summary>
    public const int XsUnsignedByte = Xs + 33;

    /// <summary>The fingerprint of <c>xs:normalizedString</c>.</summary>
    public const int XsNormalizedString = Xs + 41;

    /// <summary>The fingerprint of <c>xs:token</c>.</summary>
    public const int XsToken = Xs + 42;

    /// <summary>The fingerprint of <c>xs:language</c>.</summary>
    public const int XsLanguage = Xs + 43;

    /// <summary>The fingerprint of <c>xs:NMTOKEN</c>.</summary>
    public const int XsNmtoken = Xs + 44;

    /// <summary>The fingerprint of <c>xs:NMTOKENS</c>.</summary>
    public const int XsNmtokens = Xs + 45;

    /// <summary>The fingerprint of <c>xs:Name</c>.</summary>
    public const int XsName = Xs + 46;

    /// <summary>The fingerprint of <c>xs:NCName</c>.</summary>
    public const int XsNCName = Xs + 47;

    /// <summary>The fingerprint of <c>xs:ID</c>.</summary>
    public const int XsId = Xs + 48;

    /// <summary>The fingerprint of <c>xs:IDREF</c>.</summary>
    public const int XsIdref = Xs + 49;

    /// <summary>The fingerprint of <c>xs:IDREFS</c>.</summary>
    public const int XsIdrefs = Xs + 50;

    /// <summary>The fingerprint of <c>xs:ENTITY</c>.</summary>
    public const int XsEntity = Xs + 51;

    /// <summary>The fingerprint of <c>xs:ENTITIES</c>.</summary>
    public const int XsEntities = Xs + 52;

    /// <summary>The fingerprint of <c>xs:dateTimeStamp</c>.</summary>
    public const int XsDateTimeStamp = Xs + 53;

    /// <summary>The fingerprint of <c>xs:anyType</c>.</summary>
    public const int XsAnyType = Xs + 60;

    /// <summary>The fingerprint of <c>xs:anySimpleType</c>.</summary>
    public const int XsAnySimpleType = Xs + 61;

    /// <summary>Java <c>XS_INVALID_NAME</c>.</summary>
    public const int XsInvalidName = Xs + 62;

    /// <summary>The fingerprint of <c>xs:error</c>.</summary>
    public const int XsError = Xs + 63;

    /// <summary>The fingerprint of <c>xs:all</c>.</summary>
    public const int XsAll = Xs + 64;

    /// <summary>The fingerprint of <c>xs:alternative</c>.</summary>
    public const int XsAlternative = Xs + 65;

    /// <summary>The fingerprint of <c>xs:annotation</c>.</summary>
    public const int XsAnnotation = Xs + 66;

    /// <summary>The fingerprint of <c>xs:any</c>.</summary>
    public const int XsAny = Xs + 67;

    /// <summary>The fingerprint of <c>xs:anyAttribute</c>.</summary>
    public const int XsAnyAttribute = Xs + 68;

    /// <summary>The fingerprint of <c>xs:appinfo</c>.</summary>
    public const int XsAppinfo = Xs + 69;

    /// <summary>The fingerprint of <c>xs:assert</c>.</summary>
    public const int XsAssert = Xs + 70;

    /// <summary>The fingerprint of <c>xs:assertion</c>.</summary>
    public const int XsAssertion = Xs + 71;

    /// <summary>The fingerprint of <c>xs:attribute</c>.</summary>
    public const int XsAttribute = Xs + 72;

    /// <summary>The fingerprint of <c>xs:attributeGroup</c>.</summary>
    public const int XsAttributeGroup = Xs + 73;

    /// <summary>The fingerprint of <c>xs:choice</c>.</summary>
    public const int XsChoice = Xs + 74;

    /// <summary>The fingerprint of <c>xs:complexContent</c>.</summary>
    public const int XsComplexContent = Xs + 75;

    /// <summary>The fingerprint of <c>xs:complexType</c>.</summary>
    public const int XsComplexType = Xs + 76;

    /// <summary>The fingerprint of <c>xs:defaultOpenContent</c>.</summary>
    public const int XsDefaultOpenContent = Xs + 77;

    /// <summary>The fingerprint of <c>xs:documentation</c>.</summary>
    public const int XsDocumentation = Xs + 78;

    /// <summary>The fingerprint of <c>xs:element</c>.</summary>
    public const int XsElement = Xs + 79;

    /// <summary>The fingerprint of <c>xs:enumeration</c>.</summary>
    public const int XsEnumeration = Xs + 80;

    /// <summary>The fingerprint of <c>xs:extension</c>.</summary>
    public const int XsExtension = Xs + 81;

    /// <summary>The fingerprint of <c>xs:field</c>.</summary>
    public const int XsField = Xs + 82;

    /// <summary>The fingerprint of <c>xs:fractionDigits</c>.</summary>
    public const int XsFractionDigits = Xs + 83;

    /// <summary>The fingerprint of <c>xs:group</c>.</summary>
    public const int XsGroup = Xs + 84;

    /// <summary>The fingerprint of <c>xs:import</c>.</summary>
    public const int XsImport = Xs + 85;

    /// <summary>The fingerprint of <c>xs:include</c>.</summary>
    public const int XsInclude = Xs + 86;

    /// <summary>The fingerprint of <c>xs:key</c>.</summary>
    public const int XsKey = Xs + 87;

    /// <summary>The fingerprint of <c>xs:keyref</c>.</summary>
    public const int XsKeyref = Xs + 88;

    /// <summary>The fingerprint of <c>xs:length</c>.</summary>
    public const int XsLength = Xs + 89;

    /// <summary>The fingerprint of <c>xs:list</c>.</summary>
    public const int XsList = Xs + 90;

    /// <summary>The fingerprint of <c>xs:maxExclusive</c>.</summary>
    public const int XsMaxExclusive = Xs + 91;

    /// <summary>The fingerprint of <c>xs:maxInclusive</c>.</summary>
    public const int XsMaxInclusive = Xs + 92;

    /// <summary>The fingerprint of <c>xs:maxLength</c>.</summary>
    public const int XsMaxLength = Xs + 93;

    /// <summary>The fingerprint of <c>xs:maxScale</c>.</summary>
    public const int XsMaxScale = Xs + 94;

    /// <summary>The fingerprint of <c>xs:minExclusive</c>.</summary>
    public const int XsMinExclusive = Xs + 95;

    /// <summary>The fingerprint of <c>xs:minInclusive</c>.</summary>
    public const int XsMinInclusive = Xs + 96;

    /// <summary>The fingerprint of <c>xs:minLength</c>.</summary>
    public const int XsMinLength = Xs + 97;

    /// <summary>The fingerprint of <c>xs:minScale</c>.</summary>
    public const int XsMinScale = Xs + 98;

    /// <summary>The fingerprint of <c>xs:notation</c> (the schema element; Java <c>XS_notation</c>, renamed so it doesn't clash with <see cref="XsNotation"/>).</summary>
    public const int XsNotationElement = Xs + 99;

    /// <summary>The fingerprint of <c>xs:openContent</c>.</summary>
    public const int XsOpenContent = Xs + 100;

    /// <summary>The fingerprint of <c>xs:override</c>.</summary>
    public const int XsOverride = Xs + 101;

    /// <summary>The fingerprint of <c>xs:pattern</c>.</summary>
    public const int XsPattern = Xs + 102;

    /// <summary>The fingerprint of <c>xs:redefine</c>.</summary>
    public const int XsRedefine = Xs + 103;

    /// <summary>The fingerprint of <c>xs:restriction</c>.</summary>
    public const int XsRestriction = Xs + 104;

    /// <summary>The fingerprint of <c>xs:schema</c>.</summary>
    public const int XsSchema = Xs + 105;

    /// <summary>The fingerprint of <c>xs:selector</c>.</summary>
    public const int XsSelector = Xs + 106;

    /// <summary>The fingerprint of <c>xs:sequence</c>.</summary>
    public const int XsSequence = Xs + 107;

    /// <summary>The fingerprint of <c>xs:simpleContent</c>.</summary>
    public const int XsSimpleContent = Xs + 108;

    /// <summary>The fingerprint of <c>xs:simpleType</c>.</summary>
    public const int XsSimpleType = Xs + 109;

    /// <summary>The fingerprint of <c>xs:explicitTimezone</c>.</summary>
    public const int XsExplicitTimezone = Xs + 110;

    /// <summary>The fingerprint of <c>xs:totalDigits</c>.</summary>
    public const int XsTotalDigits = Xs + 111;

    /// <summary>The fingerprint of <c>xs:union</c>.</summary>
    public const int XsUnion = Xs + 112;

    /// <summary>The fingerprint of <c>xs:unique</c>.</summary>
    public const int XsUnique = Xs + 113;

    /// <summary>The fingerprint of <c>xs:whiteSpace</c>.</summary>
    public const int XsWhiteSpace = Xs + 114;

    /// <summary>The fingerprint of <c>xs:untyped</c>.</summary>
    public const int XsUntyped = Xs + 118;

    /// <summary>The fingerprint of <c>xs:untypedAtomic</c>.</summary>
    public const int XsUntypedAtomic = Xs + 119;

    /// <summary>The fingerprint of <c>xs:anyAtomicType</c>.</summary>
    public const int XsAnyAtomicType = Xs + 120;

    /// <summary>The fingerprint of <c>xs:yearMonthDuration</c>.</summary>
    public const int XsYearMonthDuration = Xs + 121;

    /// <summary>The fingerprint of <c>xs:dayTimeDuration</c>.</summary>
    public const int XsDayTimeDuration = Xs + 122;

    /// <summary>The fingerprint of <c>xs:numeric</c>.</summary>
    public const int XsNumeric = Xs + 123;

    /// <summary>The fingerprint of <c>xsi:type</c>.</summary>
    public const int XsiType = Xsi + 1;

    /// <summary>The fingerprint of <c>xsi:nil</c>.</summary>
    public const int XsiNil = Xsi + 2;

    /// <summary>The fingerprint of <c>xsi:schemaLocation</c>.</summary>
    public const int XsiSchemaLocation = Xsi + 3;

    /// <summary>The fingerprint of <c>xsi:noNamespaceSchemaLocation</c>.</summary>
    public const int XsiNoNamespaceSchemaLocation = Xsi + 4;

    /// <summary>The fingerprint of <c>xsi:anonymous_schemaLocationType</c>.</summary>
    public const int XsiSchemaLocationType = Xsi + 5;

    private const string SaxonB = "{" + NamespaceConstant.Saxon + "}";

    /// <summary>The Clark name of the saxon:asynchronous attribute (Java <c>SAXON_ASYCHRONOUS</c>).</summary>
    public const string SaxonAsychronous = SaxonB + "asynchronous";

    /// <summary>The Clark name of the saxon:explain attribute.</summary>
    public const string SaxonExplain = SaxonB + "explain";

    /// <summary>The names of the variables in an XQuery or XSLT catch clause (err:code and so on).</summary>
    public static IReadOnlyList<StructuredQName> ErrorVariables { get; } =
    [
        new StructuredQName("err", NamespaceUri.Err, "code"),
        new StructuredQName("err", NamespaceUri.Err, "description"),
        new StructuredQName("err", NamespaceUri.Err, "value"),
        new StructuredQName("err", NamespaceUri.Err, "module"),
        new StructuredQName("err", NamespaceUri.Err, "line-number"),
        new StructuredQName("err", NamespaceUri.Err, "column-number"),
        new StructuredQName("err", NamespaceUri.Err, "additional"),
        new StructuredQName("err", NamespaceUri.Err, "stack-trace"),
        new StructuredQName("err", NamespaceUri.Err, "map"),
    ];

    /// <summary>The name <c>xml:id</c>, with its fingerprint. (Java <c>XML_ID_NAME</c>.)</summary>
    public static INodeName XmlIdName { get; } = new FingerprintedQName("xml", NamespaceUri.Xml, "id", XmlId);

    /// <summary>The name used for an invalid name in xs: (Java <c>SQ_XS_INVALID_NAME</c>).</summary>
    public static StructuredQName SqXsInvalidName { get; } = new("xs", NamespaceUri.Schema, "invalid-name");

#pragma warning disable CA1810 // The Java binds the names in a static initializer; so does the port.
    static StandardNames()
#pragma warning restore CA1810
    {
        BindXsltName(XslAccept, "accept");
        BindXsltName(XslAccumulator, "accumulator");
        BindXsltName(XslAccumulatorRule, "accumulator-rule");
        BindXsltName(XslAnalyzeString, "analyze-string");
        BindXsltName(XslApplyImports, "apply-imports");
        BindXsltName(XslApplyTemplates, "apply-templates");
        BindXsltName(XslAccept, "accept");
        BindXsltName(XslArray, "array");
        BindXsltName(XslArrayMember, "array-member");
        BindXsltName(XslAssert, "assert");
        BindXsltName(XslAttribute, "attribute");
        BindXsltName(XslAttributeSet, "attribute-set");
        BindXsltName(XslBreak, "break");
        BindXsltName(XslCallTemplate, "call-template");
        BindXsltName(XslCatch, "catch");
        BindXsltName(XslCharacterMap, "character-map");
        BindXsltName(XslChoose, "choose");
        BindXsltName(XslComment, "comment");
        BindXsltName(XslContextItem, "context-item");
        BindXsltName(XslCopy, "copy");
        BindXsltName(XslCopyOf, "copy-of");
        BindXsltName(XslDecimalFormat, "decimal-format");
        BindXsltName(XslDocument, "document");
        BindXsltName(XslElement, "element");
        BindXsltName(XslEvaluate, "evaluate");
        BindXsltName(XslExpose, "expose");
        BindXsltName(XslFallback, "fallback");
        BindXsltName(XslForEach, "for-each");
        BindXsltName(XslForEachGroup, "for-each-group");
        BindXsltName(XslFork, "fork");
        BindXsltName(XslFunction, "function");
        BindXsltName(XslGlobalContextItem, "global-context-item");
        BindXsltName(XslIf, "if");
        BindXsltName(XslImport, "import");
        BindXsltName(XslImportSchema, "import-schema");
        BindXsltName(XslInclude, "include");
        BindXsltName(XslItemType, "item-type");
        BindXsltName(XslIterate, "iterate");
        BindXsltName(XslKey, "key");
        BindXsltName(XslMap, "map");
        BindXsltName(XslMapEntry, "map-entry");
        BindXsltName(XslMatchingSubstring, "matching-substring");
        BindXsltName(XslMerge, "merge");
        BindXsltName(XslMergeSource, "merge-source");
        BindXsltName(XslMergeAction, "merge-action");
        BindXsltName(XslMergeKey, "merge-key");
        BindXsltName(XslMessage, "message");
        BindXsltName(XslMode, "mode");
        BindXsltName(XslNextMatch, "next-match");
        BindXsltName(XslNumber, "number");
        BindXsltName(XslNamespace, "namespace");
        BindXsltName(XslNamespaceAlias, "namespace-alias");
        BindXsltName(XslNextIteration, "next-iteration");
        BindXsltName(XslNonMatchingSubstring, "non-matching-substring");
        BindXsltName(XslNote, "note");
        BindXsltName(XslOnCompletion, "on-completion");
        BindXsltName(XslOnEmpty, "on-empty");
        BindXsltName(XslOnNonEmpty, "on-non-empty");
        BindXsltName(XslOtherwise, "otherwise");
        BindXsltName(XslOutput, "output");
        BindXsltName(XslOutputCharacter, "output-character");
        BindXsltName(XslOverride, "override");
        BindXsltName(XslPackage, "package");
        BindXsltName(XslParam, "param");
        BindXsltName(XslPerformSort, "perform-sort");
        BindXsltName(XslPreserveSpace, "preserve-space");
        BindXsltName(XslProcessingInstruction, "processing-instruction");
        BindXsltName(XslRecord, "record");
        BindXsltName(XslResultDocument, "result-document");
        BindXsltName(XslSelect, "select");
        BindXsltName(XslSequence, "sequence");
        BindXsltName(XslSort, "sort");
        BindXsltName(XslSourceDocument, "source-document");
        BindXsltName(XslStripSpace, "strip-space");
        BindXsltName(XslStylesheet, "stylesheet");
        BindXsltName(XslSwitch, "switch");
        BindXsltName(XslTemplate, "template");
        BindXsltName(XslText, "text");
        BindXsltName(XslTransform, "transform");
        BindXsltName(XslTry, "try");
        BindXsltName(XslUsePackage, "use-package");
        BindXsltName(XslValueOf, "value-of");
        BindXsltName(XslVariable, "variable");
        BindXsltName(XslWithParam, "with-param");
        BindXsltName(XslWhen, "when");
        BindXsltName(XslWherePopulated, "where-populated");
        BindXsltName(XslDefaultCollation, "default-collation");
        BindXsltName(XslDefaultMode, "default-mode");
        BindXsltName(XslDefaultValidation, "default-validation");
        BindXsltName(XslExpandText, "expand-text");
        BindXsltName(XslExcludeResultPrefixes, "exclude-result-prefixes");
        BindXsltName(XslExtensionElementPrefixes, "extension-element-prefixes");
        BindXsltName(XslInheritNamespaces, "inherit-namespaces");
        BindXsltName(XslSchemaRole, "schema-role");
        BindXsltName(XslType, "type");
        BindXsltName(XslUseAttributeSets, "use-attribute-sets");
        BindXsltName(XslUseWhen, "use-when");
        BindXsltName(XslValidation, "validation");
        BindXsltName(XslVersion, "version");
        BindXsltName(XslXpathDefaultNamespace, "xpath-default-namespace");
        BindSaxonName(SaxonAssign, "assign");
        BindSaxonName(SaxonDeepUpdate, "deep-update");
        BindSaxonName(SaxonDistinct, "distinct");
        BindSaxonName(SaxonDo, "do");
        BindSaxonName(SaxonDoctype, "doctype");
        BindSaxonName(SaxonEntityRef, "entity-ref");
        BindSaxonName(SaxonOrder, "order");
        BindSaxonName(SaxonWhile, "while");
        BindSaxonName(SaxonParam, "param");
        BindSaxonName(SaxonPreprocess, "preprocess");
        BindXmlName(XmlBase, "base");
        BindXmlName(XmlSpace, "space");
        BindXmlName(XmlLang, "lang");
        BindXmlName(XmlId, "id");
        BindXmlName(XmlLangType, "_langType");
        BindXmlName(XmlSpaceType, "_spaceType");
        BindXmlName(XmlZeroLengthStringType, "_zeroLengthStringType");
        BindXsName(XsString, "string");
        BindXsName(XsBoolean, "boolean");
        BindXsName(XsDecimal, "decimal");
        BindXsName(XsFloat, "float");
        BindXsName(XsDouble, "double");
        BindXsName(XsDuration, "duration");
        BindXsName(XsDateTime, "dateTime");
        BindXsName(XsTime, "time");
        BindXsName(XsDate, "date");
        BindXsName(XsGYearMonth, "gYearMonth");
        BindXsName(XsGYear, "gYear");
        BindXsName(XsGMonthDay, "gMonthDay");
        BindXsName(XsGDay, "gDay");
        BindXsName(XsGMonth, "gMonth");
        BindXsName(XsHexBinary, "hexBinary");
        BindXsName(XsBase64Binary, "base64Binary");
        BindXsName(XsAnyUri, "anyURI");
        BindXsName(XsQName, "QName");
        BindXsName(XsNotation, "NOTATION");
        BindXsName(XsNumeric, "numeric");
        BindXsName(XsInteger, "integer");
        BindXsName(XsNonPositiveInteger, "nonPositiveInteger");
        BindXsName(XsNegativeInteger, "negativeInteger");
        BindXsName(XsLong, "long");
        BindXsName(XsInt, "int");
        BindXsName(XsShort, "short");
        BindXsName(XsByte, "byte");
        BindXsName(XsNonNegativeInteger, "nonNegativeInteger");
        BindXsName(XsPositiveInteger, "positiveInteger");
        BindXsName(XsUnsignedLong, "unsignedLong");
        BindXsName(XsUnsignedInt, "unsignedInt");
        BindXsName(XsUnsignedShort, "unsignedShort");
        BindXsName(XsUnsignedByte, "unsignedByte");
        BindXsName(XsNormalizedString, "normalizedString");
        BindXsName(XsToken, "token");
        BindXsName(XsLanguage, "language");
        BindXsName(XsNmtoken, "NMTOKEN");
        BindXsName(XsNmtokens, "NMTOKENS");
        BindXsName(XsName, "Name");
        BindXsName(XsNCName, "NCName");
        BindXsName(XsId, "ID");
        BindXsName(XsIdref, "IDREF");
        BindXsName(XsIdrefs, "IDREFS");
        BindXsName(XsEntity, "ENTITY");
        BindXsName(XsEntities, "ENTITIES");
        BindXsName(XsDateTimeStamp, "dateTimeStamp");
        BindXsName(XsAnyType, "anyType");
        BindXsName(XsAnySimpleType, "anySimpleType");
        BindXsName(XsError, "error");
        BindXsName(XsAll, "all");
        BindXsName(XsAlternative, "alternative");
        BindXsName(XsAnnotation, "annotation");
        BindXsName(XsAny, "any");
        BindXsName(XsAnyAttribute, "anyAttribute");
        BindXsName(XsAppinfo, "appinfo");
        BindXsName(XsAssert, "assert");
        BindXsName(XsAssertion, "assertion");
        BindXsName(XsAttribute, "attribute");
        BindXsName(XsAttributeGroup, "attributeGroup");
        BindXsName(XsChoice, "choice");
        BindXsName(XsComplexContent, "complexContent");
        BindXsName(XsComplexType, "complexType");
        BindXsName(XsDefaultOpenContent, "defaultOpenContent");
        BindXsName(XsDocumentation, "documentation");
        BindXsName(XsElement, "element");
        BindXsName(XsEnumeration, "enumeration");
        BindXsName(XsExplicitTimezone, "explicitTimezone");
        BindXsName(XsExtension, "extension");
        BindXsName(XsField, "field");
        BindXsName(XsFractionDigits, "fractionDigits");
        BindXsName(XsGroup, "group");
        BindXsName(XsImport, "import");
        BindXsName(XsInclude, "include");
        BindXsName(XsKey, "key");
        BindXsName(XsKeyref, "keyref");
        BindXsName(XsLength, "length");
        BindXsName(XsList, "list");
        BindXsName(XsMaxExclusive, "maxExclusive");
        BindXsName(XsMaxInclusive, "maxInclusive");
        BindXsName(XsMaxLength, "maxLength");
        BindXsName(XsMaxScale, "maxScale");
        BindXsName(XsMinExclusive, "minExclusive");
        BindXsName(XsMinInclusive, "minInclusive");
        BindXsName(XsMinLength, "minLength");
        BindXsName(XsMinScale, "minScale");
        BindXsName(XsNotationElement, "notation");
        BindXsName(XsOpenContent, "openContent");
        BindXsName(XsOverride, "override");
        BindXsName(XsPattern, "pattern");
        BindXsName(XsRedefine, "redefine");
        BindXsName(XsRestriction, "restriction");
        BindXsName(XsSchema, "schema");
        BindXsName(XsSelector, "selector");
        BindXsName(XsSequence, "sequence");
        BindXsName(XsSimpleContent, "simpleContent");
        BindXsName(XsSimpleType, "simpleType");
        BindXsName(XsTotalDigits, "totalDigits");
        BindXsName(XsUnion, "union");
        BindXsName(XsUnique, "unique");
        BindXsName(XsWhiteSpace, "whiteSpace");
        BindXsName(XsUntyped, "untyped");
        BindXsName(XsUntypedAtomic, "untypedAtomic");
        BindXsName(XsAnyAtomicType, "anyAtomicType");
        BindXsName(XsYearMonthDuration, "yearMonthDuration");
        BindXsName(XsDayTimeDuration, "dayTimeDuration");
        BindXsiName(XsiType, "type");
        BindXsiName(XsiNil, "nil");
        BindXsiName(XsiSchemaLocation, "schemaLocation");
        BindXsiName(XsiNoNamespaceSchemaLocation, "noNamespaceSchemaLocation");
        BindXsiName(XsiSchemaLocationType, "anonymous_schemaLocationType");
    }

    private static void BindXsltName(int constant, string localName)
    {
        LocalNames[constant] = localName;
        Lookup["{" + NamespaceConstant.Xslt + "}" + localName] = constant;
    }

    private static void BindSaxonName(int constant, string localName)
    {
        LocalNames[constant] = localName;
        Lookup["{" + NamespaceConstant.Saxon + "}" + localName] = constant;
    }

    private static void BindXmlName(int constant, string localName)
    {
        LocalNames[constant] = localName;
        Lookup["{" + NamespaceConstant.Xml + "}" + localName] = constant;
    }

    private static void BindXsName(int constant, string localName)
    {
        LocalNames[constant] = localName;
        Lookup["{" + NamespaceConstant.Schema + "}" + localName] = constant;
    }

    private static void BindXsiName(int constant, string localName)
    {
        LocalNames[constant] = localName;
        Lookup["{" + NamespaceConstant.SchemaInstance + "}" + localName] = constant;
    }

    /// <summary>The fingerprint of a well-known name, or -1 if it isn't one.</summary>
    public static int GetFingerprint(NamespaceUri uri, string localName)
    {
        if (uri is null)
        {
            throw new ArgumentNullException(nameof(uri));
        }
        return Lookup.TryGetValue("{" + uri + "}" + localName, out var fp) ? fp : -1;
    }

    /// <summary>The local part of a well-known name.</summary>
    public static string GetLocalName(int fingerprint) => LocalNames[fingerprint]!;

    /// <summary>The namespace of a well-known name.</summary>
    /// <exception cref="ArgumentException">The fingerprint isn't in a known namespace.</exception>
    public static NamespaceUri GetUri(int fingerprint) => (fingerprint >> 7) switch
    {
        DfltNs => NamespaceUri.Null,
        XslNs => NamespaceUri.Xslt,
        SaxonNs => NamespaceUri.Saxon,
        XmlNs => NamespaceUri.Xml,
        XsNs => NamespaceUri.Schema,
        XsiNs => NamespaceUri.SchemaInstance,
        _ => throw new ArgumentException("Unknown system fingerprint " + fingerprint),
    };

    /// <summary>A well-known name in Clark notation, <c>{uri}local</c>.</summary>
    public static string GetClarkName(int fingerprint)
    {
        var uri = GetUri(fingerprint);
        return uri == NamespaceUri.Null ? GetLocalName(fingerprint) : "{" + uri + "}" + GetLocalName(fingerprint);
    }

    /// <summary>The conventional prefix of a well-known name, or null if its namespace isn't known.</summary>
    public static string? GetPrefix(int fingerprint) => (fingerprint >> 7) switch
    {
        DfltNs => string.Empty,
        XslNs => "xsl",
        SaxonNs => "saxon",
        XmlNs => "xml",
        XsNs => "xs",
        XsiNs => "xsi",
        _ => null,
    };

    /// <summary>
    /// A well-known name as a lexical QName with its conventional prefix; "(anonymous type)" for
    /// -1, and the number in parentheses for a fingerprint that isn't a well-known name.
    /// </summary>
    public static string GetDisplayName(int fingerprint)
    {
        if (fingerprint == -1)
        {
            return "(anonymous type)";
        }
        if (fingerprint > 1023)
        {
            return "(" + fingerprint + ")";
        }
        if ((fingerprint >> 7) == Dflt)
        {
            return GetLocalName(fingerprint);
        }
        return GetPrefix(fingerprint) + ":" + GetLocalName(fingerprint);
    }

    /// <summary>A well-known name as a <see cref="StructuredQName"/> with its conventional prefix.</summary>
    public static StructuredQName GetStructuredQName(int fingerprint) =>
        new(GetPrefix(fingerprint), GetUri(fingerprint), GetLocalName(fingerprint));

    /// <summary>A well-known name as a <see cref="StructuredQName"/> with no prefix.</summary>
    public static StructuredQName GetUnprefixedQName(int fingerprint) =>
        new(string.Empty, GetUri(fingerprint), GetLocalName(fingerprint));
}
