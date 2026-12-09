<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:output method="text"/>
  <xsl:template match=".[. instance of map(*)]">
    <xsl:value-of select="?a, ?b?*" separator=","/>
  </xsl:template>
</xsl:stylesheet>
