<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:param name="stop" select="'no'"/>
  <xsl:template match="/">
    <xsl:message>Hello from xsl:message</xsl:message>
    <xsl:message terminate="{$stop}">Stopping</xsl:message>
    <done><xsl:value-of select="trace(count(//x), 'count')"/></done>
  </xsl:template>
</xsl:stylesheet>
