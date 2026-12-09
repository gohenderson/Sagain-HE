<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:param name="d"/>
  <xsl:template name="xsl:initial-template">
    <docs n="{count($d)}" x="{sum($d//x)}"/>
  </xsl:template>
</xsl:stylesheet>
