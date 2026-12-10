<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
    xmlns:f="http://example.com/f" exclude-result-prefixes="f">
  <xsl:param name="where" select="'function'"/>
  <xsl:variable name="g" select="f:fail('global variable')"/>
  <xsl:template match="/">
    <out>
      <xsl:apply-templates select="*"/>
    </out>
  </xsl:template>
  <xsl:template match="doc">
    <xsl:call-template name="t"/>
    <end/>
  </xsl:template>
  <xsl:template name="t">
    <xsl:choose>
      <xsl:when test="$where = 'function'">
        <xsl:sequence select="f:f(1)"/>
      </xsl:when>
      <xsl:when test="$where = 'variable'">
        <xsl:sequence select="$g"/>
      </xsl:when>
      <xsl:when test="$where = 'builtin'">
        <xsl:apply-templates select="x" mode="m"/>
        <end/>
      </xsl:when>
      <xsl:otherwise>
        <xsl:try>
          <xsl:sequence select="f:f(1)"/>
          <xsl:catch>
            <caught code="{$err:code}" xmlns:err="http://www.w3.org/2005/xqt-errors">
              <xsl:value-of select="$err:stack-trace" xmlns:err="http://www.w3.org/2005/xqt-errors"/>
            </caught>
          </xsl:catch>
        </xsl:try>
      </xsl:otherwise>
    </xsl:choose>
  </xsl:template>
  <xsl:mode name="m" on-no-match="shallow-skip"/>
  <xsl:template match="text()" mode="m">
    <xsl:sequence select="f:fail(string(.))"/>
  </xsl:template>
  <xsl:function name="f:f">
    <xsl:param name="n"/>
    <xsl:sequence select="if ($n gt 0) then 1 + f:f($n - 1) else 1 + f:fail('function ' || $n)"/>
  </xsl:function>
  <xsl:function name="f:fail">
    <xsl:param name="s"/>
    <xsl:sequence select="error(QName('http://example.com/', 'E02'), 'Failed in ' || $s)"/>
  </xsl:function>
</xsl:stylesheet>
