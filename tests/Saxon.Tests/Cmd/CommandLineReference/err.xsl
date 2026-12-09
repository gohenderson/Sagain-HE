<xsl:stylesheet version="3.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
  <xsl:template match="/">
    <xsl:sequence select="error(QName('http://example.com/', 'E01'), 'It went wrong')"/>
  </xsl:template>
</xsl:stylesheet>
